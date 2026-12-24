using System.Globalization;
using System.Text.RegularExpressions;
using s2industries.ZUGFeRD;
using static EveryInvoice.Ksef.Fa3NoteKind;

namespace EveryInvoice.Ksef;

/// <summary>One conversion from EN 16931 to FA(3).</summary>
internal sealed class ToFa3Conversion
{
    private const string FieldLimitKey = "Pełna treść";

    // The lowest date of type TData in the schema.
    private static readonly DateTime FirstDate = new(2016, 7, 1);

    private readonly InvoiceDescriptor _in;
    private readonly Fa3Options _options;
    private readonly Fa3Invoice _out = new();
    private readonly List<Fa3Note> _notes = new();

    private static readonly Regex Swift = new("^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$", RegexOptions.CultureInvariant);

    // A credit note has positive amounts in EN 16931. A Polish correction states the difference.
    private int _sign = 1;

    public ToFa3Conversion(InvoiceDescriptor invoice, Fa3Options options)
    {
        _in = invoice;
        _options = options;
    }

    public ToFa3Result Run()
    {
        Header();
        Parties();
        Annotations();
        VatTotals();
        References();
        Lines();
        DocumentCharges();
        Payment();
        Texts();
        if (_out.Lines.Count == 0) Note(Missing, "FaWiersz", "The invoice has no lines.");
        return new ToFa3Result(_out, _notes);
    }

    private void Note(Fa3NoteKind kind, string field, string message) => _notes.Add(new Fa3Note(kind, field, message));

    private static bool Has(string? text) => !string.IsNullOrWhiteSpace(text);

    private static string? Clean(string? text) => Has(text) ? text!.Trim() : null;

    private static string Plain(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void Unmapped(string field, string? value, string? why = null)
    {
        if (Has(value)) Note(NotMapped, field, $"'{Shorten(value!)}' was left out. {why ?? "FA(3) has no field for it."}");
    }

    private static string Shorten(string value) => value.Length <= 80 ? value : value.Substring(0, 77) + "...";

    // DodatkowyOpis takes any key and value, but only 256 characters each.
    private void Describe(string field, string key, string? value, int? line = null)
    {
        if (!Has(value)) return;
        var rest = value!.Trim();
        for (var part = 1; rest.Length > 0; part++)
        {
            var length = Math.Min(256, rest.Length);
            if (length < rest.Length && rest.LastIndexOf(' ', length) is > 100 and var space) length = space;
            if (char.IsHighSurrogate(rest[length - 1]) && length < rest.Length) length--;
            _out.Descriptions.Add(new Fa3Description
            {
                Line = line,
                Key = part == 1 ? Cut(key, 256) : Cut(key, 240) + " (" + part + ")",
                Value = rest.Substring(0, length).Trim(),
            });
            rest = rest.Substring(length).Trim();
        }
        Note(Changed, field, $"Written as additional description '{key}', because FA(3) has no field for it.");
    }

    private static string Cut(string text, int length) => text.Length <= length ? text : text.Substring(0, length);

    /// <summary>Cuts a text to the length FA(3) allows and keeps the full text as a description.</summary>
    private string? Fit(string field, string? text, int length, int? line = null)
    {
        text = Clean(text);
        if (text is null || text.Length <= length) return text;
        Describe(field, FieldLimitKey + ": " + field, text, line);
        return Cut(text, length).Trim();
    }

    private decimal? Amount(string field, decimal? value)
    {
        if (value is not { } v) return null;
        var rounded = decimal.Round(v, 2, MidpointRounding.AwayFromZero);
        if (rounded != v) Note(Changed, field, $"{Plain(v)} was rounded to {Plain(rounded)}. FA(3) allows two decimals.");
        return _sign * rounded;
    }

    private void Header()
    {
        var type = _in.Type.ToString();
        _out.CreatedAt = _options.CreatedAt ?? DateTimeOffset.UtcNow;
        _out.SystemInfo = _options.SystemInfo;
        _out.IssuePlace = _options.IssuePlace;
        _out.Currency = _in.Currency.ToString();
        _out.IssueDate = _in.InvoiceDate;
        _out.Number = Clean(_in.InvoiceNo);
        if (_out.IssueDate is null) Note(Missing, "P_1", "The invoice has no issue date.");
        if (_out.Number is null) Note(Missing, "P_2", "The invoice has no number.");

        if (type.Contains("CreditNote"))
        {
            _out.Kind = Fa3Kind.KOR;
            _sign = -1;
            Note(Changed, "Type", "A credit note becomes a correcting invoice (KOR). All amounts and quantities got the opposite sign, because FA(3) states differences.");
        }
        else if (type.Contains("Corre")) // Correction and the ...CorrectiveInvoice types
        {
            _out.Kind = Fa3Kind.KOR;
            Note(Assumed, "Type", "A corrected invoice becomes a correcting invoice (KOR). The amounts are taken as differences. If they are the new full amounts, they must be changed.");
        }
        else if (type.Contains("Prepayment")) _out.Kind = Fa3Kind.ZAL;
        else if (_in.Type is not (InvoiceType.Invoice or InvoiceType.SelfBilledInvoice))
            Note(Changed, "Type", $"FA(3) has no type for {type}. It became an ordinary invoice (VAT).");
        _out.SelfBilling = type.StartsWith("Self", StringComparison.Ordinal);

        if (_in.BillingPeriodStart is not null || _in.BillingPeriodEnd is not null)
        {
            _out.PeriodStart = _in.BillingPeriodStart ?? _in.BillingPeriodEnd;
            _out.PeriodEnd = _in.BillingPeriodEnd ?? _in.BillingPeriodStart;
            if (_in.BillingPeriodStart is null || _in.BillingPeriodEnd is null)
                Note(Assumed, "BillingPeriod", "Only one end of the billing period is given. FA(3) needs both, so both have the same date.");
            if (_in.ActualDeliveryDate is { } delivered)
                Unmapped("ActualDeliveryDate", Day(delivered), "FA(3) takes either a date or a period, and the period was used.");
        }
        else _out.SupplyDate = _in.ActualDeliveryDate;

        Unmapped("Name", _in.Name);
        Unmapped("BusinessProcess", _in.BusinessProcess);
        if (_in.IsTest) Note(NotMapped, "IsTest", "FA(3) has no test mark. Do not send this invoice to the production system.");
        _out.BuyerIsLocalAuthorityUnit = Choice(_options.BuyerIsLocalAuthorityUnit, "JST", "the buyer is not a sub-unit of a local authority");
        _out.BuyerIsVatGroupMember = Choice(_options.BuyerIsVatGroupMember, "GV", "the buyer is not a member of a VAT group");
    }

    private bool Choice(bool? value, string field, string assumption)
    {
        if (value is null) Note(Assumed, field, $"FA(3) asks for it. Taken: {assumption}.");
        return value ?? false;
    }

    private void Parties()
    {
        _out.Seller = Party(new Fa3Party(), "Seller", _in.Seller, _in.SellerContact, null);
        var numbers = Registrations(_in.SellerTaxRegistration);
        _out.Seller.Nip = FindNip(numbers, _in.Seller);
        if (_out.Seller.Nip is null) Note(Missing, "Podmiot1/NIP", "The seller has no Polish tax number (NIP, ten digits). Only a seller with a NIP can issue in KSeF.");
        foreach (var other in numbers.Where(n => _out.Seller.Nip is null || Nip.Normalize(n) != _out.Seller.Nip))
            Unmapped("SellerTaxRegistration", other, "FA(3) takes one tax number of the seller, the NIP. A number is a NIP when it starts with PL or the address is in Poland.");
        if (_out.Seller.Name is null) Note(Missing, "Podmiot1/Nazwa", "The seller has no name.");
        if (_out.Seller.Address is null) Note(Missing, "Podmiot1/Adres", "The seller has no address.");
        Unmapped("SellerElectronicAddress", Address(_in.SellerElectronicAddress), "KSeF does not deliver to electronic addresses.");
        Describe("SellerReferenceNo", "Numer referencyjny sprzedawcy", _in.SellerReferenceNo);

        _out.Buyer = Party(new Fa3Party(), "Buyer", _in.Buyer, _in.BuyerContact, _in.BuyerTaxRegistration);
        if (_in.Buyer?.ID?.ID is { } id && Has(id)) _out.Buyer.CustomerNumber = Fit("Buyer.ID", id, 256);
        if (_in.Buyer?.ID?.SchemeID is { } scheme) Unmapped("Buyer.ID.SchemeID", scheme.ToString());
        Unmapped("BuyerElectronicAddress", Address(_in.BuyerElectronicAddress), "KSeF does not deliver to electronic addresses.");

        if (_in.SellerTaxRepresentative is { } representative)
        {
            var party = Party(new Fa3AuthorisedParty { Role = 3 }, "SellerTaxRepresentative", representative, null, null);
            var regs = Registrations(_in.SellerTaxRepresentativeTaxRegistration);
            party.Nip = FindNip(regs, representative);
            if (party.Nip is null) Note(Missing, "PodmiotUpowazniony/NIP", "The tax representative has no NIP.");
            foreach (var other in regs.Where(n => party.Nip is null || Nip.Normalize(n) != party.Nip)) Unmapped("SellerTaxRepresentativeTaxRegistration", other);
            Unmapped("SellerTaxRepresentative.ID", representative.ID?.ID);
            _out.AuthorisedParty = party;
        }
        else
            foreach (var other in Registrations(_in.SellerTaxRepresentativeTaxRegistration)) Unmapped("SellerTaxRepresentativeTaxRegistration", other);

        Third("Payee", _in.Payee, null, null, 1, null);
        Third("Invoicer", _in.Invoicer, _in.InvoicerContact, null, 5, null);
        Third("Invoicee", _in.Invoicee, null, _in.GetInvoiceeTaxRegistration(), null, "Odbiorca faktury");
        Third("ShipTo", _in.ShipTo, _in.ShipToContact, _in.GetShipToTaxRegistration(), null, "Miejsce dostawy");
        Third("UltimateShipTo", _in.UltimateShipTo, _in.UltimateShipToContact, null, null, "Końcowy odbiorca dostawy");
        Third("ShipFrom", _in.ShipFrom, null, null, null, "Miejsce wysyłki");
        if (_in.Payee is not null)
            Note(Assumed, "Payee", "The payee was written as factor (role 1) and its bank account as the account of the factor.");
    }

    // Tax numbers of other countries can have ten digits too, even with a matching check digit. So a
    // number without PL counts only when the party is in Poland.
    private static string? FindNip(List<string> numbers, Party? party) =>
        numbers.Where(n => n.StartsWith("PL", StringComparison.OrdinalIgnoreCase)).Select(Nip.Normalize)
            .Concat(party?.Country == CountryCodes.PL ? numbers.Select(Nip.Normalize) : Array.Empty<string>())
            .FirstOrDefault(n => n is not null);

    private static string? Address(ElectronicAddress? address) => address is null || !Has(address.Address) ? null : address.ElectronicAddressSchemeID + " " + address.Address;

    private void Third(string field, Party? party, Contact? contact, List<TaxRegistration>? registrations, int? role, string? otherRole)
    {
        if (party is null)
        {
            foreach (var number in Registrations(registrations)) Unmapped(field + "TaxRegistration", number);
            ContactNotes(field + "Contact", contact);
            Unmapped(field + "Contact.EmailAddress", contact?.EmailAddress);
            Unmapped(field + "Contact.PhoneNo", contact?.PhoneNo);
            return;
        }
        var third = Party(new Fa3ThirdParty { Role = role, OtherRole = otherRole }, field, party, contact, registrations);
        if (Clean(party.ID?.ID) is { } id && third is { Nip: null, EuVatNumber: null, OtherId: null }) third.OtherId = Fit(field + ".ID", id, 50);
        else Unmapped(field + ".ID", Id(party.ID));
        if (third.Name is null && third.Address is null && third.Nip is null && third.OtherId is null && third.EuVatNumber is null)
        {
            Note(NotMapped, field, "The party has neither a name, an address nor a number and was left out.");
            return;
        }
        _out.ThirdParties.Add(third);
        if (otherRole is not null) Note(Changed, field, $"Written as third party (Podmiot3) with the role '{otherRole}'.");
    }

    private T Party<T>(T to, string field, Party? from, Contact? contact, List<TaxRegistration>? registrations) where T : Fa3Party
    {
        to.Name = Fit(field + ".Name", from?.Name, 512);
        to.Address = Address(field, from);
        if (from is not null)
        {
            Unmapped(field + ".Description", from.Description);
            Unmapped(field + ".ContactName", from.ContactName);
            if (from.GlobalID is { ID: var global, SchemeID: var scheme } && Has(global))
            {
                if (scheme == GlobalIDSchemeIdentifiers.GLN && to.Address is not null && global.Trim().Length <= 13) to.Address.Gln = global.Trim();
                else Unmapped(field + ".GlobalID", Id(from.GlobalID));
            }
            if (field == "Seller") Unmapped("Seller.ID", Id(from.ID));
            Unmapped(field + ".SpecifiedLegalOrganization.ID", Id(from.SpecifiedLegalOrganization?.ID),
                "It may belong into KRS or REGON of the footer (Registers), but the invoice does not say which register it is from.");
            if (Clean(from.SpecifiedLegalOrganization?.TradingBusinessName) is { } trading && trading != to.Name)
                Unmapped(field + ".SpecifiedLegalOrganization.TradingBusinessName", trading);
        }
        var phone = Clean(contact?.PhoneNo);
        if (phone?.Length > 16) phone = phone.Replace(" ", "").Replace("-", "");
        if (phone?.Length > 16)
        {
            Unmapped(field + "Contact.PhoneNo", phone, "FA(3) allows 16 characters.");
            phone = null;
        }
        var email = Clean(contact?.EmailAddress);
        if (email is not null && (email.Trim('@') != email || email.IndexOf('@') < 0 || email.Length > 255))
        {
            Unmapped(field + "Contact.EmailAddress", email, "It does not have the form of an e-mail address.");
            email = null;
        }
        if (phone is not null || email is not null) to.Contacts.Add(new Fa3Contact { Email = email, Phone = phone });
        ContactNotes(field + "Contact", contact);
        if (registrations is not null) Identify(to, field, from, registrations);
        return to;
    }

    private void ContactNotes(string field, Contact? contact)
    {
        Unmapped(field + ".Name", contact?.Name);
        Unmapped(field + ".OrgUnit", contact?.OrgUnit);
        Unmapped(field + ".FaxNo", contact?.FaxNo);
    }

    private Fa3Address? Address(string field, Party? party)
    {
        if (party is null) return null;
        var street = Join(", ", party.Street, party.Street2, party.AddressLine3);
        var city = Join(", ", Join(" ", party.Postcode, party.City), party.CountrySubdivisionName);
        if (street.Length == 0 && city.Length == 0)
        {
            Unmapped(field + ".Country", party.Country?.ToString(), "An address in FA(3) needs at least one line besides the country.");
            return null;
        }
        if (party.Country is null) Note(Missing, field + ".Country", "The address has no country.");
        return new Fa3Address
        {
            Country = party.Country?.ToString(),
            Line1 = Fit(field + ".Street", street.Length > 0 ? street : city, 512),
            Line2 = street.Length > 0 ? Fit(field + ".City", city, 512) : null,
        };
    }

    private static string Join(string separator, params string?[] parts) =>
        string.Join(separator, parts.Where(Has).Select(p => p!.Trim()));

    private static string? Id(GlobalID? id) => id is null ? null : Join(" ", id.SchemeID?.ToString(), id.ID);

    /// <summary>A whole party in one text, for places where FA(3) has no party.</summary>
    private static string Whole(Party party) => Join(", ", Id(party.ID), Id(party.GlobalID), party.Name, Id(party.SpecifiedLegalOrganization?.ID),
        party.SpecifiedLegalOrganization?.TradingBusinessName, party.ContactName, party.Street, party.Street2, party.AddressLine3,
        Join(" ", party.Postcode, party.City), party.CountrySubdivisionName, party.Country?.ToString(), party.Description);

    private static string Whole(AbstractTradeAllowanceCharge a) => Join(", ", (a.ChargeIndicator ? "+" : "-") + Plain(a.ActualAmount) + " " + a.Currency,
        a.Amount != 0 && a.Amount != a.ActualAmount ? Plain(a.Amount) : null, a.Reason, a.BasisAmount is { } b ? "od " + Plain(b) : null, a.ChargePercentage is { } p ? Plain(p) + "%" : null,
        (a as TradeAllowance)?.ReasonCode?.ToString() ?? (a as TradeCharge)?.ReasonCode?.ToString(), a.Tax is null ? null : Whole(a.Tax));

    private static string Whole(Tax t) => Join(" ", t.TypeCode?.ToString(), t.CategoryCode?.ToString(), Plain(t.Percent) + "%", t.BasisAmount == 0 ? null : Plain(t.BasisAmount),
        t.TaxAmount == 0 ? null : Plain(t.TaxAmount), t.LineTotalBasisAmount is { } l ? Plain(l) : null, t.AllowanceChargeBasisAmount is { } a ? Plain(a) : null,
        t.ExemptionReasonCode?.ToString(), t.ExemptionReason, t.TaxPointDate is { } d ? Day(d) : null, t.DueDateTypeCode?.ToString());

    private static List<string> Registrations(IEnumerable<TaxRegistration>? registrations) =>
        (registrations ?? Array.Empty<TaxRegistration>()).Select(r => Clean(r?.No)).OfType<string>().Distinct().ToList();

    private void Identify(Fa3Party to, string field, Party? from, List<TaxRegistration> registrations)
    {
        // A VAT number says more than a national tax number, so it goes first.
        var numbers = Registrations(registrations.OrderBy(r => r.SchemeID == TaxRegistrationSchemeID.VA ? 0 : 1));
        foreach (var number in numbers)
        {
            if (to is not { Nip: null, EuVatNumber: null, OtherId: null })
            {
                if (Nip.Normalize(number) is { } same && same == to.Nip) continue;
                Unmapped(field + "TaxRegistration", number, "FA(3) takes one tax number for each party.");
                continue;
            }
            var compact = number.Replace(" ", "").ToUpperInvariant();
            var prefix = compact.Length > 2 && char.IsLetter(compact[0]) && char.IsLetter(compact[1]) ? compact.Substring(0, 2) : null;
            if (prefix == "GR") prefix = "EL";
            var country = prefix == "EL" ? "GR" : prefix ?? from?.Country?.ToString();
            if ((prefix ?? country) == "PL" && Nip.Normalize(number) is { } nip) to.Nip = nip;
            else if (prefix is not null && prefix != "PL" && Fa3Codes.EuPrefixes.Contains(prefix) && compact.Length <= 14)
            {
                to.EuVatPrefix = prefix;
                to.EuVatNumber = compact.Substring(2);
            }
            else
            {
                to.OtherIdCountry = country;
                to.OtherId = Fit(field + "TaxRegistration", number, 50);
            }
        }
        if (field == "Buyer" && numbers.Count == 0)
            Note(Assumed, "Podmiot2/BrakID", "The buyer has no tax number. The invoice says so (BrakID), as for a sale to a consumer.");
    }

    private bool BuyerIsForeign => _out.Buyer.Nip is null
        && (_out.Buyer.EuVatPrefix ?? _in.Buyer?.Country?.ToString() ?? "PL") != "PL";

    /// <summary>Finds the total a tax belongs to and the code for a line with this tax.</summary>
    private (Fa3VatGroup Group, string? Rate, decimal? ForeignRate) Classify(TaxCategoryCodes? category, decimal percent, TaxExemptionReasonCodes? reason)
    {
        if (MarginOf(reason) != Fa3Margin.None) return (Fa3VatGroup.Margin, null, null);
        switch (category)
        {
            case TaxCategoryCodes.Z: return (Fa3VatGroup.ZeroDomestic, "0 KR", null);
            case TaxCategoryCodes.K: return (Fa3VatGroup.ZeroIntraCommunity, "0 WDT", null);
            case TaxCategoryCodes.G: return (Fa3VatGroup.ZeroExport, "0 EX", null);
            case TaxCategoryCodes.E: return (Fa3VatGroup.Exempt, "zw", null);
            case TaxCategoryCodes.AE when !BuyerIsForeign: return (Fa3VatGroup.ReverseCharge, "oo", null);
            case TaxCategoryCodes.AE when _out.Buyer.EuVatNumber is not null: return (Fa3VatGroup.EuServices, "np II", null);
            case TaxCategoryCodes.AE or TaxCategoryCodes.O or TaxCategoryCodes.L or TaxCategoryCodes.M: return (Fa3VatGroup.OutsidePoland, "np I", null);
        }
        return percent switch
        {
            23 or 22 => (Fa3VatGroup.Standard, Plain(percent), null),
            8 or 7 => (Fa3VatGroup.Reduced, Plain(percent), null),
            5 => (Fa3VatGroup.SuperReduced, "5", null),
            4 or 3 => (Fa3VatGroup.TaxiFlatRate, Plain(percent), null),
            0 => (Fa3VatGroup.ZeroDomestic, "0 KR", null),
            _ => (Fa3VatGroup.OneStopShop, null, percent),
        };
    }

    private static Fa3Margin MarginOf(TaxExemptionReasonCodes? reason) => reason switch
    {
        TaxExemptionReasonCodes.VATEX_EU_D => Fa3Margin.Travel,
        TaxExemptionReasonCodes.VATEX_EU_F => Fa3Margin.SecondHand,
        TaxExemptionReasonCodes.VATEX_EU_I => Fa3Margin.Art,
        TaxExemptionReasonCodes.VATEX_EU_J => Fa3Margin.Antiques,
        _ => Fa3Margin.None,
    };

    private void Annotations()
    {
        // Date type 72 (date of payment) as VAT point is how EN 16931 expresses cash accounting.
        var cash = _in.Taxes.Any(t => t.DueDateTypeCode == DateTypeCodes.PaymentDate);
        if (_options.CashMethod is { } given) _out.CashMethod = given;
        else if (cash)
        {
            _out.CashMethod = true;
            Note(Assumed, "P_16", "VAT falls due with the payment, so the cash method (metoda kasowa) was set.");
        }
        else Choice(null, "P_16", "the seller does not use the cash method");
        foreach (var tax in _in.Taxes)
        {
            if (tax.TaxPointDate is { } point) Unmapped("Tax.TaxPointDate", Day(point));
            if (tax.DueDateTypeCode is { } code && (code != DateTypeCodes.PaymentDate || !_out.CashMethod)) Unmapped("Tax.DueDateTypeCode", code.ToString());
            if (tax.LineTotalBasisAmount is { } lines) Unmapped("Tax.LineTotalBasisAmount", Plain(lines), "It is part of the taxable amount.");
            if (tax.AllowanceChargeBasisAmount is { } charges) Unmapped("Tax.AllowanceChargeBasisAmount", Plain(charges), "It is part of the taxable amount.");
        }
        _out.SplitPayment = Choice(_options.SplitPayment, "P_18A", "split payment is not mandatory");
        _out.ReverseCharge = _in.Taxes.Any(t => t.CategoryCode == TaxCategoryCodes.AE)
            || _in.TradeLineItems.Any(l => l.TaxCategoryCode == TaxCategoryCodes.AE);
        _out.Margin = _in.Taxes.Select(t => MarginOf(t.ExemptionReasonCode)).FirstOrDefault(m => m != Fa3Margin.None);
        if (_in.Taxes.Any(t => t.CategoryCode == TaxCategoryCodes.K))
        {
            _out.Seller.VatPrefix = "PL";
            Note(Assumed, "PrefiksPodatnika", "The invoice has intra-Community supplies, so the seller's NIP got the prefix PL.");
        }

        foreach (var tax in _in.Taxes)
        {
            var reason = Clean(tax.ExemptionReason);
            var code = tax.ExemptionReasonCode?.ToString().Replace('_', '-');
            if (tax.CategoryCode != TaxCategoryCodes.E || MarginOf(tax.ExemptionReasonCode) != Fa3Margin.None)
            {
                Unmapped("Tax.ExemptionReason", Join(" ", code, reason), "FA(3) expresses it with the VAT rate code or the margin scheme.");
                continue;
            }
            if (_out.Exemption is not null)
            {
                Unmapped("Tax.ExemptionReason", Join(" ", code, reason), "FA(3) takes one legal basis for the whole invoice.");
                continue;
            }
            _out.Exemption = new Fa3Exemption();
            if (reason is null && code is null) Note(Missing, "P_19A", "The invoice has exempt items, but no legal basis for the exemption.");
            else if (code?.StartsWith("VATEX-EU-", StringComparison.Ordinal) == true)
            {
                _out.Exemption.EuDirective = Fit("Tax.ExemptionReason", reason ?? "art. " + code.Substring(9).Replace("-", " ") + " dyrektywy 2006/112/WE", 256);
                if (reason is not null) Unmapped("Tax.ExemptionReasonCode", code, "The reason in words was used.");
            }
            else
            {
                _out.Exemption.OtherBasis = Fit("Tax.ExemptionReason", reason ?? code, 256);
                Note(Assumed, "P_19C", "The legal basis was written as 'other'. If it is a provision of the Polish VAT act it belongs into P_19A, if it is one of directive 2006/112/EC into P_19B.");
                if (reason is not null) Unmapped("Tax.ExemptionReasonCode", code);
            }
        }
        if (_out.Exemption is null && _in.TradeLineItems.Any(l => l.TaxCategoryCode == TaxCategoryCodes.E && MarginOf(l.TaxExemptionReasonCode) == Fa3Margin.None))
        {
            _out.Exemption = new Fa3Exemption();
            Note(Missing, "P_19A", "The invoice has exempt lines, but no legal basis for the exemption.");
        }
    }

    private void VatTotals()
    {
        foreach (var tax in _in.Taxes)
        {
            if (tax.TypeCode is not (null or TaxTypes.VAT))
            {
                Note(NotMapped, "Taxes", $"A tax of type {tax.TypeCode} over {Plain(tax.TaxAmount)} was left out. FA(3) states VAT only.");
                continue;
            }
            var (group, _, foreign) = Classify(tax.CategoryCode, tax.Percent, tax.ExemptionReasonCode);
            if (foreign is { } rate)
                Note(Assumed, "P_13_5", $"{Plain(rate)}% is not a Polish rate. It was written as foreign VAT under the EU one stop shop.");
            if (tax.CategoryCode is TaxCategoryCodes.L or TaxCategoryCodes.M)
                Note(Assumed, "P_13_8", "IGIC and IPSI are not VAT. The amount was written as a supply outside Poland.");
            var total = _out.VatTotals.FirstOrDefault(t => t.Group == group);
            if (total is null) _out.VatTotals.Add(total = new Fa3VatTotal { Group = group, Net = 0 });
            total.Net += Amount("Tax.BasisAmount", tax.BasisAmount);
            if (group <= Fa3VatGroup.OneStopShop) total.Tax = (total.Tax ?? 0) + Amount("Tax.TaxAmount", tax.TaxAmount);
            else if (tax.TaxAmount != 0) Unmapped("Tax.TaxAmount", Plain(tax.TaxAmount), "There should be no tax on this kind of supply.");
        }

        _out.Total = Amount("GrandTotalAmount", _in.GrandTotalAmount);
        if (_out.Total is null) Note(Missing, "P_15", "The invoice has no total amount.");

        var taxed = _out.VatTotals.Where(t => t.Group < Fa3VatGroup.OneStopShop).ToList();
        var inPln = _in.TaxCurrency is null or CurrencyCodes.PLN ? _in.TaxTotalAmountInAccountingCurrency : null;
        if (_in.TaxCurrency is { } currency && _in.TaxTotalAmountInAccountingCurrency is null) Unmapped("TaxCurrency", currency.ToString());
        if (_in.TaxTotalAmountInAccountingCurrency is { } accounting && inPln is null)
            Unmapped("TaxTotalAmountInAccountingCurrency", Plain(accounting) + " " + _in.TaxCurrency, "FA(3) wants the tax in PLN.");
        if (_in.Currency == CurrencyCodes.PLN)
        {
            if (inPln is { } same) Unmapped("TaxTotalAmountInAccountingCurrency", Plain(same), "The invoice is in PLN already.");
        }
        else if (taxed.Count == 1 && inPln is not null) taxed[0].TaxInPln = Amount("TaxTotalAmountInAccountingCurrency", inPln);
        else if (taxed.Count > 0)
            Note(Missing, "P_14_xW", inPln is null
                ? "The invoice is not in PLN. FA(3) wants the tax in PLN too, and the invoice does not state it."
                : $"The tax in PLN ({Plain(inPln.Value)}) is given in one sum. FA(3) wants it for each VAT rate.");
    }

    private void References()
    {
        var terms = new Fa3Terms();
        AddReference(terms.Orders, "OrderNo", _in.OrderNo, _in.OrderDate);
        AddReference(terms.Contracts, "ContractReferencedDocument", _in.ContractReferencedDocument?.ID, _in.ContractReferencedDocument?.IssueDateTime);
        Unmapped("ContractReferencedDocument.LineID", _in.ContractReferencedDocument?.LineID);
        Unmapped("DeliveryNoteReferencedDocument.LineID", _in.DeliveryNoteReferencedDocument?.LineID);
        terms.DeliveryTerms = _in.ApplicableTradeDeliveryTermsCode?.ToString();
        foreach (var batch in _in.TradeLineItems.Select(l => Clean(l.BatchID)).OfType<string>().Distinct())
            terms.BatchNumbers.Add(Fit("TradeLineItem.BatchID", batch, 256)!);
        if (terms.Orders.Count + terms.Contracts.Count + terms.BatchNumbers.Count > 0 || terms.DeliveryTerms is not null) _out.Terms = terms;
        if (_in.TransportMode is { } mode) Unmapped("TransportMode", mode.ToString(), "FA(3) states it only together with the carrier and the load.");

        Warehouse("DeliveryNoteReferencedDocument", _in.DeliveryNoteReferencedDocument);
        Warehouse("DespatchAdviceReferencedDocument", _in.DespatchAdviceReferencedDocument);
        Describe("ReceivingAdviceReferencedDocument", "Potwierdzenie odbioru", WithDate(_in.ReceivingAdviceReferencedDocument));
        Describe("SellerOrderReferencedDocument", "Numer zamówienia sprzedawcy", WithDate(_in.SellerOrderReferencedDocument));
        Describe("ReferenceOrderNo", "Referencja nabywcy", _in.ReferenceOrderNo);
        if (_in.SpecifiedProcuringProject is { } project) Describe("SpecifiedProcuringProject", "Projekt", Join(" ", project.ID, project.Name));
        foreach (var account in _in._ReceivableSpecifiedTradeAccountingAccounts)
            Describe("ReceivableSpecifiedTradeAccountingAccounts", "Konto księgowe", Join(" ", account.TradeAccountID, account.TradeAccountTypeCode?.ToString()));
        foreach (var document in _in.AdditionalReferencedDocuments) Additional("AdditionalReferencedDocuments", document, null);

        var correction = new Fa3Correction();
        foreach (var reference in _in.GetInvoiceReferencedDocuments())
        {
            var number = Clean(reference.ID);
            if (number is null)
            {
                Unmapped("InvoiceReferencedDocument", WithDate(reference), "It has no number.");
                continue;
            }
            var ksef = _options.KsefNumbers.TryGetValue(number, out var known) ? known : null;
            if (_out.Kind == Fa3Kind.KOR)
            {
                correction.Invoices.Add(new Fa3CorrectedInvoice { Number = Fit("InvoiceReferencedDocument", number, 256), IssueDate = reference.IssueDateTime, KsefNumber = ksef });
                if (reference.IssueDateTime is null) Note(Missing, "DataWystFaKorygowanej", $"The date of the corrected invoice {number} is not given.");
            }
            else if (reference.TypeCode is InvoiceType.PrepaymentInvoice or InvoiceType.SelfPrepaymentInvoice)
            {
                _out.Kind = Fa3Kind.ROZ;
                _out.AdvanceInvoices.Add(new Fa3InvoiceNumber { KsefNumber = ksef, Number = ksef is null ? Fit("InvoiceReferencedDocument", number, 256) : null });
                Note(Assumed, "RodzajFaktury", "The invoice refers to an advance invoice, so it became a final invoice (ROZ).");
            }
            else
            {
                Describe("InvoiceReferencedDocument", "Powiązana faktura", WithDate(reference));
                continue;
            }
            if (ksef is null) Note(Assumed, "NrKSeFN", $"Invoice {number} was written as issued outside KSeF. If it has a KSeF number, give it in Fa3Options.KsefNumbers.");
        }
        if (_out.Kind != Fa3Kind.KOR) return;
        _out.Correction = correction;
        if (correction.Invoices.Count == 0) Note(Missing, "DaneFaKorygowanej", "The invoice does not say which invoice it corrects.");
    }

    private void AddReference(List<Fa3Reference> list, string field, string? number, DateTime? date)
    {
        if (Has(number) || date is not null) list.Add(new Fa3Reference { Number = Fit(field, number, 256), Date = date });
    }

    private static string? WithDate(BaseReferencedDocument? document) => document is null ? null
        : Join(" ", document.ID, document.IssueDateTime is { } date ? "(" + Day(date) + ")" : null, (document as InvoiceReferencedDocument)?.TypeCode?.ToString());

    private void Warehouse(string field, BaseReferencedDocument? document)
    {
        if (document is null) return;
        if (Has(document.ID))
        {
            _out.WarehouseDocuments.Add(Fit(field, document.ID, 256)!);
            Note(Changed, field, "Written as number of a warehouse issue note (WZ).");
        }
        if (document.IssueDateTime is { } date) Unmapped(field + ".IssueDateTime", Day(date), "WZ holds the number only.");
    }

    private void Additional(string field, AdditionalReferencedDocument document, int? line)
    {
        Describe(field, "Dokument dodatkowy", Join(" ", WithDate(document), document.LineID, document.Name, document.URIID, document.Filename,
            document.TypeCode?.ToString(), document.ReferenceTypeCode?.ToString()), line);
        if (document.AttachmentBinaryObject is { Length: > 0 } bytes)
            Note(NotMapped, field, $"The attached file {document.Filename} ({bytes.Length} bytes) was left out. FA(3) cannot hold files.");
    }

    private void Lines()
    {
        foreach (var item in _in.TradeLineItems)
        {
            var line = new Fa3Line { Number = _out.Lines.Count + 1 };
            var id = item.AssociatedDocument?.LineID;
            var n = line.Number;
            var comments = (item.AssociatedDocument?.Notes ?? new List<Note>()).Select(c => c.Content).ToList();

            if (item.AssociatedDocument?.LineStatusReasonCode is LineStatusReasonCodes.GROUP or LineStatusReasonCodes.INFORMATION
                || (!Has(item.Name) && item.BilledQuantity == 0 && item.LineTotalAmount is null or 0 && item.NetUnitPrice == 0))
            {
                foreach (var text in comments.Prepend(Join(": ", item.Name, item.Description)))
                    Describe("TradeLineItem " + id, "Informacja", text);
                Note(Changed, "TradeLineItem " + id, "The line carries no amount of its own and was not written as an invoice line.");
                continue;
            }
            _out.Lines.Add(line);
            if (id != n.ToString(CultureInfo.InvariantCulture))
                Note(Changed, "TradeLineItem.LineID", $"Line '{id}' has the number {n}. FA(3) numbers the lines 1, 2, 3.");
            if (item.AssociatedDocument?.LineStatusCode is { } state) Unmapped($"Line {n} LineStatusCode", state.ToString());
            if (Has(item.AssociatedDocument?.ParentLineID))
                Unmapped($"Line {n} ParentLineID", item.AssociatedDocument!.ParentLineID, "FA(3) has no sub-lines.");

            line.Name = Fit($"Line {n} Name", item.Name, 512, n) ?? Fit($"Line {n} Description", item.Description, 512, n);
            if (line.Name is null) Note(Missing, "P_7", $"Line {n} has no name.");
            if (Has(item.Name)) Describe($"Line {n} Description", "Opis", item.Description, n);
            foreach (var comment in comments) Describe($"Line {n} Note", "Uwagi", comment, n);

            line.SellerCode = Fit($"Line {n} SellerAssignedID", item.SellerAssignedID, 50, n);
            Describe($"Line {n} BuyerAssignedID", "Kod nabywcy", item.BuyerAssignedID, n);
            Describe($"Line {n} IndustryAssignedID", "Kod branżowy", item.IndustryAssignedID, n);
            Describe($"Line {n} ModelID", "Numer modelu", item.ModelID, n);
            Describe($"Line {n} BrandName", "Marka", item.BrandName, n);
            Describe($"Line {n} ModelName", "Model", item.ModelName, n);
            if (item.GlobalID is { } global && Has(global.ID))
            {
                if (global.SchemeID is GlobalIDSchemeIdentifiers.EAN or null && global.ID.Trim().Length <= 20) line.Gtin = global.ID.Trim();
                else Describe($"Line {n} GlobalID", "Identyfikator globalny " + global.SchemeID, global.ID, n);
            }
            Classifications(item, line);
            foreach (var c in item.ApplicableProductCharacteristics) Describe($"Line {n} characteristic", Clean(c.Description) ?? "Cecha", Clean(c.Value) ?? (Has(c.Description) ? "-" : null), n);
            foreach (var p in item.IncludedReferencedProducts)
                Describe($"Line {n} IncludedReferencedProducts", "Składnik", Join(" ", p.Name, p.Description, p.SellerAssignedID, p.BuyerAssignedID, p.IndustryAssignedID, Id(p.GlobalID), p.UnitQuantity is { } q ? Plain(q) : null, p.UnitCode?.ToString()), n);
            if (item.OriginTradeCountry is { } origin) Describe($"Line {n} OriginTradeCountry", "Kraj pochodzenia", origin.ToString(), n);

            Prices(item, line);

            line.SupplyDate = item.ActualDeliveryDate;
            if (item.BillingPeriodStart is not null || item.BillingPeriodEnd is not null)
                Describe($"Line {n} BillingPeriod", "Okres rozliczeniowy", Join(" - ", item.BillingPeriodStart is { } s ? Day(s) : "", item.BillingPeriodEnd is { } e ? Day(e) : ""), n);
            LineReference(n, "BuyerOrderReferencedDocument", "Zamówienie nabywcy", item.BuyerOrderReferencedDocument, item.BuyerOrderReferencedDocument?.LineID);
            LineReference(n, "SellerOrderReferencedDocument", "Zamówienie sprzedawcy", item.SellerOrderReferencedDocument, null);
            LineReference(n, "ContractReferencedDocument", "Umowa", item.ContractReferencedDocument, item.ContractReferencedDocument?.LineID);
            LineReference(n, "DeliveryNoteReferencedDocument", "Dokument dostawy", item.DeliveryNoteReferencedDocument, item.DeliveryNoteReferencedDocument?.LineID);
            foreach (var document in item.AdditionalReferencedDocuments) Additional($"Line {n} AdditionalReferencedDocuments", document, n);
            foreach (var account in item.ReceivableSpecifiedTradeAccountingAccounts ?? new List<ReceivableSpecifiedTradeAccountingAccount>())
                Describe($"Line {n} ReceivableSpecifiedTradeAccountingAccounts", "Konto księgowe", Join(" ", account.TradeAccountID, account.TradeAccountTypeCode?.ToString()), n);
            LineParty(n, "ShipTo", item.ShipTo);
            LineParty(n, "UltimateShipTo", item.UltimateShipTo);
        }
    }

    private void LineReference(int n, string field, string key, BaseReferencedDocument? document, string? line)
    {
        if (document is null) return;
        Describe($"Line {n} {field}", key, Join(", poz. ", WithDate(document), line), n);
    }

    private void LineParty(int n, string field, Party? party)
    {
        if (party is not null)
            Describe($"Line {n} {field}", field == "ShipTo" ? "Miejsce dostawy" : "Końcowy odbiorca dostawy", Whole(party), n);
    }

    private void Classifications(TradeLineItem item, Fa3Line line)
    {
        foreach (var c in item.DesignatedProductClassifications)
        {
            // HS is the first six digits of a combined nomenclature code.
            if (c.ListID == DesignatedProductClassificationClassCodes.HS && line.Cn is null && c.ClassCode?.Length <= 50)
            {
                line.Cn = c.ClassCode;
                Note(Changed, $"Line {line.Number} classification", "The HS code was written as code of the combined nomenclature (CN).");
                Unmapped($"Line {line.Number} classification name", Join(" ", c.ListVersionID, c.ClassName));
            }
            else Describe($"Line {line.Number} classification", "Klasyfikacja", Join(" ", c.ListID?.ToString(), c.ListVersionID, c.ClassCode, c.ClassName), line.Number);
        }
    }

    private void Prices(TradeLineItem item, Fa3Line line)
    {
        var n = line.Number;
        line.Unit = item.UnitCode is { } unit
            ? Fa3Codes.Units.Where(u => u.Code == unit).Select(u => u.Text).FirstOrDefault() ?? unit.ToString().TrimStart('_') : null;
        line.Quantity = _sign * item.BilledQuantity;
        if (line.Quantity is { } quantity && decimal.Round(quantity, 6) != quantity)
        {
            line.Quantity = decimal.Round(quantity, 6, MidpointRounding.AwayFromZero);
            Note(Changed, $"Line {n} BilledQuantity", $"{Plain(quantity)} was rounded. FA(3) allows six decimals.");
        }
        var exact = item.NetQuantity is { } per && per != 0 ? item.NetUnitPrice / per : item.NetUnitPrice;
        line.NetPrice = decimal.Round(exact, 8, MidpointRounding.AwayFromZero);
        if (item.NetQuantity is { } basis && basis != 0 && basis != 1)
            Note(Changed, $"Line {n} NetQuantity", $"The price for {Plain(basis)} units was turned into the price for one unit.");
        else if (line.NetPrice != exact) Note(Changed, $"Line {n} NetUnitPrice", "The price was rounded. FA(3) allows eight decimals.");
        if (item.GrossUnitPrice is { } gross && gross != item.NetUnitPrice)
            Unmapped($"Line {n} GrossUnitPrice", Plain(gross), "The net price already contains the discount.");
        foreach (var a in item.TradeAllowanceCharges)
            Unmapped($"Line {n} price discount or charge", Whole(a), "The net price already contains it.");
        if (item.GrossQuantity is { } grossBasis && grossBasis != 1) Unmapped($"Line {n} GrossQuantity", Plain(grossBasis));

        decimal discount = 0;
        foreach (var a in item.SpecifiedTradeAllowanceCharges)
        {
            if (!a.ChargeIndicator) discount += a.ActualAmount;
            if (a.ChargeIndicator || Has(a.Reason) || a.BasisAmount is not null || a.ChargePercentage is not null || a.Tax is not null || a.Amount != 0)
                Describe($"Line {n} allowance or charge", a.ChargeIndicator ? "Dopłata" : "Rabat", Whole(a), n);
        }
        if (discount != 0) line.Discount = _sign * discount;
        if (item.TotalAllowanceChargeAmount is { } sum && sum != 0 && item.SpecifiedTradeAllowanceCharges.Count == 0)
            Unmapped($"Line {n} TotalAllowanceChargeAmount", Plain(sum));

        line.NetAmount = Amount($"Line {n} LineTotalAmount", item.LineTotalAmount);
        if (line.NetAmount is null)
        {
            var charges = item.SpecifiedTradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount);
            line.NetAmount = _sign * decimal.Round(exact * item.BilledQuantity - discount + charges, 2, MidpointRounding.AwayFromZero);
            Note(Assumed, $"Line {n} LineTotalAmount", "The line has no net amount. It was calculated from quantity and price.");
        }

        var (group, rate, foreign) = Classify(item.TaxCategoryCode, item.TaxPercent, item.TaxExemptionReasonCode);
        if (item.TaxCategoryCode == TaxCategoryCodes.E && _out.Margin != Fa3Margin.None && _out.Exemption is null) rate = null;
        line.VatRate = rate;
        line.OneStopShopRate = foreign;
        if (item.TaxType is not (null or TaxTypes.VAT)) Unmapped($"Line {n} TaxType", item.TaxType.ToString(), "FA(3) states VAT only.");
        if (Has(item.TaxExemptionReason) && !_in.Taxes.Any(t => t.ExemptionReason == item.TaxExemptionReason))
            Describe($"Line {n} TaxExemptionReason", "Podstawa zwolnienia", item.TaxExemptionReason, n);
        if (item.TaxExemptionReasonCode is { } code && !_in.Taxes.Any(t => t.ExemptionReasonCode == code))
            Unmapped($"Line {n} TaxExemptionReasonCode", code.ToString().Replace('_', '-'));
        Describe($"Line {n} ChargeFreeQuantity", "Ilość bezpłatna", Join(" ", item.ChargeFreeQuantity is { } free ? Plain(free) : null, item.ChargeFreeUnitCode?.ToString()), n);
        Describe($"Line {n} PackageQuantity", "Liczba opakowań", Join(" ", item.PackageQuantity is { } packages ? Plain(packages) : null, item.PackageUnitCode?.ToString()), n);
    }

    // FA(3) has no allowances and charges for the whole invoice. As lines they keep the sum of the
    // lines equal to the totals for each VAT rate.
    private void DocumentCharges()
    {
        foreach (var a in _in.TradeAllowanceCharges)
        {
            var reason = Clean(a.Reason) ?? (a is TradeAllowance { ReasonCode: { } r } ? r.ToString() : a is TradeCharge { ReasonCode: { } c } ? c.ToString() : null);
            ChargeLine(a.ChargeIndicator ? "TradeCharge" : "TradeAllowance", reason ?? (a.ChargeIndicator ? "Dopłata" : "Rabat"),
                a.ChargeIndicator ? a.ActualAmount : -a.ActualAmount, a.Tax);
        }
        foreach (var s in _in.ServiceCharges) ChargeLine("ServiceCharge", Clean(s.Description) ?? "Koszty dostawy", s.Amount, s.Tax);
    }

    private void ChargeLine(string field, string name, decimal amount, Tax? tax)
    {
        var line = new Fa3Line { Number = _out.Lines.Count + 1, Quantity = _sign };
        line.Name = Fit(field, name, 512, line.Number);
        line.NetAmount = Amount(field, amount);
        line.NetPrice = _sign * line.NetAmount;
        if (tax is null) Note(Missing, field, $"The VAT rate of '{Shorten(name)}' is not given.");
        else (_, line.VatRate, line.OneStopShopRate) = Classify(tax.CategoryCode, tax.Percent, tax.ExemptionReasonCode);
        _out.Lines.Add(line);
        Note(Changed, field, $"Written as line {line.Number}, because FA(3) has no allowances or charges for the whole invoice.");
    }

    private void Payment()
    {
        var payment = new Fa3Payment();
        var settlement = new Fa3Settlement();

        // Payments that were made. FA(3) wants a date for each. Without one they are a deduction.
        var dated = _in.AdvancePayments.Where(p => p.PaidAmount is not null && p.FormattedReceivedDateTime is not null).ToList();
        foreach (var advance in _in.AdvancePayments)
        {
            if (advance.InvoiceSpecifiedReferencedDocument is { } invoice) Describe("AdvancePayment", "Faktura zaliczkowa", WithDate(invoice));
            foreach (var tax in advance.IncludedTradeTaxes) Unmapped("AdvancePayment.IncludedTradeTaxes", Whole(tax), "FA(3) states it on the advance invoice.");
            if (advance.PaidAmount is null != advance.FormattedReceivedDateTime is null)
                Unmapped("AdvancePayment", advance.PaidAmount is { } amount ? Plain(amount) : Day(advance.FormattedReceivedDateTime!.Value), "FA(3) wants both amount and date of a payment.");
        }
        foreach (var p in dated)
            payment.PartialPayments.Add(new Fa3PartialPayment { Amount = Amount("AdvancePayment.PaidAmount", p.PaidAmount), Date = p.FormattedReceivedDateTime });
        var paid = _in.TotalPrepaidAmount ?? _in.AdvancePayments.Sum(p => p.PaidAmount) ?? 0;
        var covered = dated.Sum(p => p.PaidAmount) ?? 0;
        payment.PartialPaymentsCoverAll = covered != 0 && covered == _in.GrandTotalAmount;
        if (payment.PartialPayments.Count == 1 && payment.PartialPaymentsCoverAll)
        {
            payment.PaidOn = payment.PartialPayments[0].Date;
            payment.PartialPayments.Clear();
        }
        if (paid != covered)
        {
            settlement.Deductions.Add(new Fa3SettlementItem { Amount = Amount("TotalPrepaidAmount", paid - covered), Reason = "Kwota już zapłacona" });
            Note(Changed, "TotalPrepaidAmount", "The amount already paid has no date. It was written as a deduction (Rozliczenie/Odliczenia).");
        }
        if (_in.RoundingAmount is { } rounding && rounding != 0)
        {
            (rounding > 0 ? settlement.Charges : settlement.Deductions).Add(
                new Fa3SettlementItem { Amount = Amount("RoundingAmount", Math.Abs(rounding)), Reason = "Zaokrąglenie" });
            Note(Changed, "RoundingAmount", "Written as an addition or deduction (Rozliczenie).");
        }
        if (settlement.Charges.Count + settlement.Deductions.Count > 0)
        {
            if (settlement.Charges.Count > 0) settlement.ChargeTotal = settlement.Charges.Sum(c => c.Amount);
            if (settlement.Deductions.Count > 0) settlement.DeductionTotal = settlement.Deductions.Sum(c => c.Amount);
            // The schema defines DoZaplaty as P_15 plus the additions minus the deductions.
            settlement.AmountDue = (_out.Total ?? 0) + (settlement.ChargeTotal ?? 0) - (settlement.DeductionTotal ?? 0);
            _out.Settlement = settlement;
        }
        var due = (_in.GrandTotalAmount ?? 0) - paid + (_in.RoundingAmount ?? 0);
        if (_in.DuePayableAmount is { } payable && payable != due)
            Unmapped("DuePayableAmount", Plain(payable), $"It is not the total minus the paid amount plus rounding, which is {Plain(due)}.");

        foreach (var other in _in.ThirdPartyPayments)
            Unmapped("ThirdPartyPayments", Join(" ", Plain(other.Amount), Clean(other.Type), Clean(other.Description)),
                "It is collected for somebody else and does not belong to the total of the invoice. The buyer must learn about it in another way.");

        foreach (var term in _in.PaymentTerms) Term(payment, term);
        Means(payment);

        foreach (var account in _in.CreditorBankAccounts)
        {
            var number = Clean(account.IBAN)?.Replace(" ", "") ?? Clean(account.ID);
            var swift = Clean(account.BIC)?.Replace(" ", "").ToUpperInvariant();
            if (number is null || number.Length is < 10 or > 34)
            {
                Unmapped("CreditorBankAccount", Join(", ", number, swift, account.Bankleitzahl, account.BankName, account.Name), "FA(3) takes account numbers of 10 to 34 characters.");
                continue;
            }
            if (swift is not null && !Swift.IsMatch(swift))
            {
                Unmapped("CreditorBankAccount.BIC", swift, "It does not have the form of a BIC.");
                swift = null;
            }
            (_in.Payee is null ? payment.Accounts : payment.FactorAccounts).Add(new Fa3BankAccount
            {
                Number = number,
                Swift = swift,
                BankName = Fit("CreditorBankAccount.BankName", account.BankName, 256),
                Description = Fit("CreditorBankAccount.Name", account.Name, 256),
            });
            if (Has(account.IBAN)) Unmapped("CreditorBankAccount.ID", account.ID);
            Unmapped("CreditorBankAccount.Bankleitzahl", account.Bankleitzahl);
        }
        foreach (var account in _in.DebitorBankAccounts)
            Unmapped("DebitorBankAccount", Join(", ", account.IBAN, account.ID, account.BIC, account.Bankleitzahl, account.BankName, account.Name), "FA(3) states the accounts of the seller only.");

        if (payment.PaidOn is not null || payment.PartialPayments.Count + payment.DueDates.Count + payment.Accounts.Count + payment.FactorAccounts.Count > 0
            || (payment.Method ?? (object?)payment.OtherMethod ?? payment.CashDiscount) is not null) _out.Payment = payment;
    }

    private void Term(Fa3Payment payment, PaymentTerms term)
    {
        if (term.DueDate is { } due)
        {
            if (due >= FirstDate) payment.DueDates.Add(new Fa3DueDate { Date = due });
            else Unmapped("PaymentTerms.DueDate", Day(due), "FA(3) takes dates from 1 July 2016 here.");
        }
        var isDiscount = term.PaymentTermsType == PaymentTermsType.Skonto || (term.PaymentTermsType is null && term.Percentage is > 0);
        if (isDiscount && payment.CashDiscount is null && (term.Percentage ?? term.ActualAmount) is not null)
        {
            payment.CashDiscount = term.Percentage is { } percent ? Plain(percent) + "%" : Plain(term.ActualAmount!.Value) + " " + _out.Currency;
            payment.CashDiscountTerms = Fit("PaymentTerms.Description", term.Description, 256)
                ?? (term.DueDays is { } days ? days + " dni" : term.MaturityDate is { } until ? Day(until) : "-");
            Note(Changed, "PaymentTerms", "The cash discount was written as text (Skonto).");
        }
        else
        {
            Describe("PaymentTerms.Description", "Warunki płatności", term.Description);
            Unmapped("PaymentTerms.Percentage", term.Percentage is { } p ? Plain(p) : null);
        }
        Unmapped("PaymentTerms.DueDays", term.DueDays?.ToString(CultureInfo.InvariantCulture), "FA(3) states a date or the terms in words.");
        Unmapped("PaymentTerms.MaturityDate", term.MaturityDate is { } m ? Day(m) : null);
        Unmapped("PaymentTerms.BaseAmount", term.BaseAmount is { } b ? Plain(b) : null);
        Unmapped("PaymentTerms.ActualAmount", term.ActualAmount is { } a ? Plain(a) : null);
        if (term.PaymentTermsType == PaymentTermsType.Verzug) Unmapped("PaymentTerms.PaymentTermsType", "late payment surcharge");
    }

    private void Means(Fa3Payment payment)
    {
        Describe("PaymentReference", "Tytuł płatności", _in.PaymentReference);
        if (_in.PaymentMeans is not { } means) return;
        payment.Method = means.TypeCode switch
        {
            PaymentMeansTypeCodes.InCash => 1,
            PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.CreditCard or PaymentMeansTypeCodes.DebitCard => 2,
            PaymentMeansTypeCodes.Cheque or PaymentMeansTypeCodes.BankCheque or PaymentMeansTypeCodes.CertifiedCheque or PaymentMeansTypeCodes.LocalCheque => 4,
            PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.PaymentToBankAccount or PaymentMeansTypeCodes.SEPACreditTransfer => 6,
            _ => null,
        };
        if (payment.Method is null && means.TypeCode is { } code)
        {
            payment.OtherMethod = code switch
            {
                PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit => "polecenie zapłaty",
                PaymentMeansTypeCodes.ClearingBetweenPartners => "kompensata",
                _ => Clean(means.Information) is { Length: <= 256 } text ? text : code.ToString(),
            };
            Note(Changed, "PaymentMeans", $"Payment method {code} was written in words: {payment.OtherMethod}.");
        }
        if (means.Information?.Trim() != payment.OtherMethod) Describe("PaymentMeans.Information", "Sposób płatności", means.Information);
        Describe("PaymentMeans.SEPACreditorIdentifier", "Identyfikator wierzyciela SEPA", means.SEPACreditorIdentifier);
        Describe("PaymentMeans.SEPAMandateReference", "Numer mandatu SEPA", means.SEPAMandateReference);
        if (means.FinancialCard is { } card)
        {
            if (Has(card.Id)) Note(NotMapped, "PaymentMeans.FinancialCard.Id", "The card number was left out. FA(3) has no field for it.");
            Unmapped("PaymentMeans.FinancialCard.CardholderName", card.CardholderName);
        }
    }

    private void Texts()
    {
        foreach (var note in _in.Notes)
        {
            Describe("Notes", note.SubjectCode is { } subject ? "Uwagi " + subject : "Uwagi", note.Content);
            if (note.ContentCode is { } content) Unmapped("Notes.ContentCode", content.ToString());
        }
        // The sums of lines, allowances, charges and tax are not in FA(3) as such. They follow from
        // the totals for each VAT rate, so they only matter when they say something else.
        var net = _in.Taxes.Sum(t => t.BasisAmount);
        if (_in.TaxBasisAmount is { } basis && basis != net) Unmapped("TaxBasisAmount", Plain(basis), $"It is not the sum of the VAT breakdown, which is {Plain(net)}.");
        var tax = _in.Taxes.Sum(t => t.TaxAmount);
        if (_in.TaxTotalAmount is { } total && total != tax) Unmapped("TaxTotalAmount", Plain(total), $"It is not the sum of the VAT breakdown, which is {Plain(tax)}.");
        Sum("LineTotalAmount", _in.LineTotalAmount, _in.TradeLineItems.Sum(l => l.LineTotalAmount ?? 0));
        Sum("AllowanceTotalAmount", _in.AllowanceTotalAmount, _in.TradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
        Sum("ChargeTotalAmount", _in.ChargeTotalAmount, _in.TradeAllowanceCharges.Where(a => a.ChargeIndicator).Sum(a => a.ActualAmount) + _in.ServiceCharges.Sum(s => s.Amount));

        void Sum(string field, decimal? stated, decimal calculated)
        {
            if (stated is { } s && s != calculated) Unmapped(field, Plain(s), $"It is not the sum of the single amounts, which is {Plain(calculated)}.");
        }
    }
}
