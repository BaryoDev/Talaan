using System.Globalization;
using s2industries.ZUGFeRD;
using static EveryInvoice.Ksef.Fa3NoteKind;

namespace EveryInvoice.Ksef;

/// <summary>One conversion from FA(3) to EN 16931.</summary>
internal sealed class FromFa3Conversion
{
    private readonly Fa3Invoice _in;
    private readonly InvoiceDescriptor _out = new() { Seller = new Party(), Buyer = new Party() };
    private readonly List<Fa3Note> _notes = new();

    // Set for a correction that lowers the amount: it becomes a credit note with positive amounts.
    private int _sign = 1;

    public FromFa3Conversion(Fa3Invoice invoice) => _in = invoice;

    public FromFa3Result Run()
    {
        foreach (var path in _in.NotRead) Note(NotMapped, path, "This part of FA(3) is not covered by the model.");
        Header();
        Parties();
        Annotations();
        VatTotals();
        foreach (var line in _in.Lines) Line(line);
        Totals();
        Payment();
        References();
        foreach (var d in _in.Descriptions)
            if (d.Line is null || !_in.Lines.Any(l => l.Number == d.Line)) _out.AddNote(Join(": ", d.Key, d.Value));
        foreach (var text in _in.FooterTexts) _out.AddNote(text);
        foreach (var r in _in.Registers) Text("Rejestry", "Rejestry", Join(", ", r.FullName, Labelled("KRS", r.Krs), Labelled("REGON", r.Regon), Labelled("BDO", r.Bdo)));
        return new FromFa3Result(_out, _notes);
    }

    private void Note(Fa3NoteKind kind, string field, string message) => _notes.Add(new Fa3Note(kind, field, message));

    private static bool Has(string? text) => !string.IsNullOrWhiteSpace(text);

    private static string Join(string separator, params string?[] parts) => string.Join(separator, parts.Where(Has).Select(p => p!.Trim()));

    private static string? Labelled(string label, string? value) => Has(value) ? label + " " + value : null;

    private static string Plain(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Keeps a value as an invoice note, because EN 16931 has no field for it.</summary>
    private void Text(string element, string label, string? value)
    {
        if (!Has(value)) return;
        _out.AddNote(label + ": " + value);
        Note(Changed, element, "Written as an invoice note, because EN 16931 has no field for it.");
    }

    private void Unmapped(string element, string? value, string? why = null)
    {
        if (Has(value)) Note(NotMapped, element, $"'{value}' was left out. {why ?? "EN 16931 has no field for it."}");
    }

    private static TEnum? Code<TEnum>(string? text) where TEnum : struct =>
        Has(text) && char.IsLetter(text!.Trim()[0]) && Enum.TryParse(text.Trim(), false, out TEnum value) ? value : null;

    private void Header()
    {
        _out.InvoiceNo = _in.Number;
        _out.InvoiceDate = _in.IssueDate;
        if (!Has(_in.Number)) Note(Missing, "P_2", "The invoice has no number.");
        if (_in.IssueDate is null) Note(Missing, "P_1", "The invoice has no issue date.");
        if (Code<CurrencyCodes>(_in.Currency) is { } currency) _out.Currency = currency;
        else Note(Missing, "KodWaluty", $"The currency '{_in.Currency}' is not known.");
        _out.ActualDeliveryDate = _in.SupplyDate;
        _out.BillingPeriodStart = _in.PeriodStart;
        _out.BillingPeriodEnd = _in.PeriodEnd;
        Text("P_1M", "Miejsce wystawienia", _in.IssuePlace);
        Unmapped("SystemInfo", _in.SystemInfo);

        var isCorrection = _in.Kind is Fa3Kind.KOR or Fa3Kind.KOR_ZAL or Fa3Kind.KOR_ROZ;
        if (isCorrection && _in.Total is < 0)
        {
            _sign = -1;
            _out.Type = _in.SelfBilling ? InvoiceType.SelfBilledCreditNote : InvoiceType.CreditNote;
            Note(Changed, "RodzajFaktury", "A correction that lowers the amount becomes a credit note. All amounts and quantities got the opposite sign.");
        }
        else if (isCorrection)
        {
            _out.Type = InvoiceType.Correction;
            Note(Changed, "RodzajFaktury", "The correction becomes a corrected invoice (384). Its amounts are differences, not new full amounts.");
        }
        else _out.Type = _in.Kind == Fa3Kind.ZAL ? (_in.SelfBilling ? InvoiceType.SelfPrepaymentInvoice : InvoiceType.PrepaymentInvoice)
            : _in.SelfBilling ? InvoiceType.SelfBilledInvoice : InvoiceType.Invoice;
        if (_in.Kind is Fa3Kind.ROZ or Fa3Kind.UPR or Fa3Kind.KOR_ROZ or Fa3Kind.KOR_ZAL)
        {
            var after = isCorrection ? Fa3Kind.KOR : _in.AdvanceInvoices.Count > 0 ? Fa3Kind.ROZ : Fa3Kind.VAT;
            Note(Changed, "RodzajFaktury", $"EN 16931 has no type for {_in.Kind}. It became {_out.Type}, and converted back to FA(3) it is {after}.");
        }
        if (isCorrection && _in.SelfBilling && _sign > 0) Unmapped("P_17", "samofakturowanie", "The invoice type for corrections does not say it.");
        if (_in.BuyerIsLocalAuthorityUnit) Unmapped("JST", "1");
        if (_in.BuyerIsVatGroupMember) Unmapped("GV", "1");
    }

    private void Parties()
    {
        _out.Seller = Party("Podmiot1", _in.Seller);
        if (_in.Seller.Nip is { } nip) _out.AddSellerTaxRegistration("PL" + nip, TaxRegistrationSchemeID.VA);
        else Note(Missing, "Podmiot1/NIP", "The seller has no NIP.");
        _out.SellerContact = Contact("Podmiot1", _in.Seller);
        if (_in.Seller.Status is { } status) Text("StatusInfoPodatnika", "Status podatnika", status.ToString(CultureInfo.InvariantCulture));

        _out.Buyer = Party("Podmiot2", _in.Buyer);
        if (TaxNumber(_in.Buyer) is { } number)
        {
            var isVat = _in.Buyer.OtherId is null || _in.Buyer.Nip is not null || _in.Buyer.EuVatNumber is not null;
            _out.AddBuyerTaxRegistration(number, isVat ? TaxRegistrationSchemeID.VA : TaxRegistrationSchemeID.FC);
        }
        _out.BuyerContact = Contact("Podmiot2", _in.Buyer);
        if (Has(_in.Buyer.CustomerNumber)) _out.Buyer.ID = new GlobalID(null, _in.Buyer.CustomerNumber);

        foreach (var party in _in.ThirdParties)
        {
            var name = "Podmiot3" + (party.Role is { } r ? " rola " + r : " " + party.OtherRole);
            if (party.Role == 1 && _out.Payee is null)
            {
                _out.Payee = Party(name, party);
                if (TaxNumber(party) is { } id) _out.Payee.ID = new GlobalID(null, id);
                ContactText(name, party);
            }
            else if (party.Role == 2 && _out.ShipTo is null)
            {
                _out.ShipTo = Party(name, party);
                if (TaxNumber(party) is { } id) _out.ShipTo.ID = new GlobalID(null, id);
                ContactText(name, party);
                Note(Assumed, name, "The recipient became the ship-to party.");
            }
            else
            {
                Text(name, name, Whole(party));
                Rest(name, party);
                ContactText(name, party);
            }
            if (party.Share is { } share) Unmapped(name + "/Udzial", Plain(share));
            Unmapped(name + "/NrKlienta", party.CustomerNumber);
        }
        if (_in.AuthorisedParty is not { } authorised) return;
        if (authorised.Role == 3)
        {
            _out.SellerTaxRepresentative = Party("PodmiotUpowazniony", authorised);
            if (authorised.Nip is { } id) _out.AddSellerTaxRepresentativeTaxRegistration("PL" + id, TaxRegistrationSchemeID.VA);
        }
        else
        {
            Text("PodmiotUpowazniony", authorised.Role switch { 1 => "Organ egzekucyjny", 2 => "Komornik sądowy", _ => "Podmiot upoważniony" }, Whole(authorised));
            Rest("PodmiotUpowazniony", authorised);
        }
        ContactText("PodmiotUpowazniony", authorised);
    }

    private static string? TaxNumber(Fa3Party p) => p.Nip is not null ? "PL" + p.Nip
        : p.InternalId ?? (p.EuVatNumber is not null ? p.EuVatPrefix + p.EuVatNumber : p.OtherId);

    /// <summary>A whole party in one text, for places where EN 16931 has no party.</summary>
    private static string Whole(Fa3Party p) =>
        Join(", ", p.Name, TaxNumber(p), p.Address?.Line1, p.Address?.Line2, p.Address?.Country, Labelled("GLN", p.Address?.Gln));

    private Party Party(string element, Fa3Party from)
    {
        var to = new Party { Name = from.Name };
        if (from.Address is { } address)
        {
            to.Country = Country(element, address.Country);
            // The two lines are free text. A second line that starts with a postcode is the usual form.
            to.Street = address.Line1;
            var second = address.Line2?.Trim() ?? "";
            var space = second.IndexOf(' ');
            if (space > 0 && second.Substring(0, space).Any(char.IsDigit) && second.Substring(0, space).All(c => char.IsDigit(c) || c == '-'))
                (to.Postcode, to.City) = (second.Substring(0, space), second.Substring(space + 1));
            else if (second.Length > 0)
            {
                to.City = second;
                Note(Assumed, element + "/AdresL2", $"'{second}' does not start with a postcode. It was taken as the city.");
            }
            else Note(Missing, element + "/AdresL2", "The address has one line, so the city is not known.");
            if (Has(address.Gln)) to.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, address.Gln);
        }
        Rest(element, from);
        return to;
    }

    // What neither a party of EN 16931 nor the text about a party holds.
    private void Rest(string element, Fa3Party from)
    {
        Unmapped(element + "/NrEORI", from.Eori);
        Unmapped(element + "/IDNabywcy", from.BuyerKey);
        if (from.OtherId is not null) Unmapped(element + "/KodKraju", from.OtherIdCountry, "It is the country of the tax number.");
        if (from.PostalAddress is { } postal)
            Text(element + "/AdresKoresp", "Adres korespondencyjny", Join(", ", from.Name, postal.Line1, postal.Line2, postal.Country, Labelled("GLN", postal.Gln)));
    }

    private CountryCodes? Country(string element, string? code)
    {
        if (!Has(code)) return null;
        var country = Code<CountryCodes>(code);
        if (country is null) Unmapped(element + "/KodKraju", code, "The country code is not known.");
        return country;
    }

    private Contact? Contact(string element, Fa3Party from)
    {
        foreach (var more in from.Contacts.Skip(1)) Text(element + "/DaneKontaktowe", "Kontakt", Join(", ", more.Email, more.Phone));
        return from.Contacts.Count == 0 ? null : new Contact { EmailAddress = from.Contacts[0].Email, PhoneNo = from.Contacts[0].Phone };
    }

    private void ContactText(string element, Fa3Party from)
    {
        foreach (var c in from.Contacts) Text(element + "/DaneKontaktowe", "Kontakt " + element, Join(", ", c.Email, c.Phone));
    }

    private void Annotations()
    {
        if (_in.SplitPayment) Text("P_18A", "Adnotacja", "mechanizm podzielonej płatności");
        if (_in.CashMethod) Text("P_16", "Adnotacja", "metoda kasowa");
        if (_in.ReverseCharge) Text("P_18", "Adnotacja", "odwrotne obciążenie");
        if (_in.SimplifiedTriangulation) Text("P_23", "Adnotacja", "VAT: Faktura WE uproszczona na mocy art. 135-138 ustawy o ptu");
        if (_in.CashRegisterSale) Unmapped("FP", "1");
        if (_in.RelatedParties) Unmapped("TP", "1");
        if (_in.ExciseRefund) Unmapped("ZwrotAkcyzy", "1");
    }

    /// <summary>Tax category and rate for a line code (P_12) or a total.</summary>
    private static (TaxCategoryCodes Category, decimal Percent) Tax(string rate) => rate switch
    {
        "0 KR" => (TaxCategoryCodes.Z, 0),
        "0 WDT" => (TaxCategoryCodes.K, 0),
        "0 EX" => (TaxCategoryCodes.G, 0),
        "zw" => (TaxCategoryCodes.E, 0),
        "oo" or "np II" => (TaxCategoryCodes.AE, 0),
        "np I" => (TaxCategoryCodes.O, 0),
        _ => (TaxCategoryCodes.S, decimal.TryParse(rate, NumberStyles.None, CultureInfo.InvariantCulture, out var p) ? p : 0),
    };

    private (TaxCategoryCodes Category, decimal Percent, TaxExemptionReasonCodes? Code, string? Reason) Tax(Fa3VatTotal total)
    {
        decimal Rate(decimal usual, string old) => _in.Lines.Any(l => l.VatRate == old) && !_in.Lines.Any(l => l.VatRate == Plain(usual))
            ? decimal.Parse(old, CultureInfo.InvariantCulture) : usual;
        switch (total.Group)
        {
            case Fa3VatGroup.Standard: return (TaxCategoryCodes.S, Rate(23, "22"), null, null);
            case Fa3VatGroup.Reduced: return (TaxCategoryCodes.S, Rate(8, "7"), null, null);
            case Fa3VatGroup.SuperReduced: return (TaxCategoryCodes.S, 5, null, null);
            case Fa3VatGroup.TaxiFlatRate: return (TaxCategoryCodes.S, Rate(4, "3"), null, null);
            case Fa3VatGroup.OneStopShop:
                var rates = _in.Lines.Select(l => l.OneStopShopRate).OfType<decimal>().Distinct().ToList();
                if (rates.Count != 1) Note(Missing, "P_13_5", "The lines do not give one rate for the foreign VAT, so the breakdown has no rate.");
                return (TaxCategoryCodes.S, rates.Count == 1 ? rates[0] : 0, null, null);
            case Fa3VatGroup.ZeroDomestic: return (TaxCategoryCodes.Z, 0, null, null);
            case Fa3VatGroup.ZeroIntraCommunity: return (TaxCategoryCodes.K, 0, TaxExemptionReasonCodes.VATEX_EU_IC, "Wewnątrzwspólnotowa dostawa towarów");
            case Fa3VatGroup.ZeroExport: return (TaxCategoryCodes.G, 0, TaxExemptionReasonCodes.VATEX_EU_G, "Eksport towarów");
            case Fa3VatGroup.Exempt:
                var e = _in.Exemption;
                return (TaxCategoryCodes.E, 0, null, e?.PolishLaw ?? e?.EuDirective ?? e?.OtherBasis ?? "Zwolnione od podatku");
            case Fa3VatGroup.OutsidePoland: return (TaxCategoryCodes.O, 0, TaxExemptionReasonCodes.VATEX_EU_O, "Nie podlega opodatkowaniu w Polsce");
            case Fa3VatGroup.EuServices:
            case Fa3VatGroup.ReverseCharge: return (TaxCategoryCodes.AE, 0, TaxExemptionReasonCodes.VATEX_EU_AE, "Odwrotne obciążenie");
            default:
                return _in.Margin switch
                {
                    Fa3Margin.Travel => (TaxCategoryCodes.E, 0, TaxExemptionReasonCodes.VATEX_EU_D, "procedura marży dla biur podróży"),
                    Fa3Margin.SecondHand => (TaxCategoryCodes.E, 0, TaxExemptionReasonCodes.VATEX_EU_F, "procedura marży - towary używane"),
                    Fa3Margin.Art => (TaxCategoryCodes.E, 0, TaxExemptionReasonCodes.VATEX_EU_I, "procedura marży - dzieła sztuki"),
                    Fa3Margin.Antiques => (TaxCategoryCodes.E, 0, TaxExemptionReasonCodes.VATEX_EU_J, "procedura marży - przedmioty kolekcjonerskie i antyki"),
                    _ => (TaxCategoryCodes.E, 0, (TaxExemptionReasonCodes?)null, "procedura marży"),
                };
        }
    }

    private void VatTotals()
    {
        decimal inPln = 0;
        var hasPln = false;
        foreach (var total in _in.VatTotals)
        {
            var (category, percent, code, reason) = Tax(total);
            _out.AddApplicableTradeTax(_sign * (total.Net ?? 0), percent, _sign * (total.Tax ?? 0), TaxTypes.VAT, category,
                exemptionReasonCode: code, exemptionReason: reason);
            if (total.Group == Fa3VatGroup.EuServices) Note(Changed, "P_13_9", "Written as reverse charge (AE). FA(3) keeps EU services apart.");
            if (total.Group == Fa3VatGroup.TaxiFlatRate) Note(Changed, "P_13_4", "The flat rate for taxis was written as an ordinary VAT rate.");
            if (total.TaxInPln is not { } pln) continue;
            inPln += pln;
            hasPln = true;
        }
        if (_in.Margin != Fa3Margin.None && !_in.VatTotals.Any(t => t.Group == Fa3VatGroup.Margin))
            Text("PMarzy", "Adnotacja", "procedura marży " + _in.Margin);
        if (_in.Exemption is { } e && !_in.VatTotals.Any(t => t.Group == Fa3VatGroup.Exempt))
            Text("P_19", "Podstawa zwolnienia", e.PolishLaw ?? e.EuDirective ?? e.OtherBasis);
        if (hasPln) _out.SetTaxTotalInAccountingCurrency(_sign * inPln, CurrencyCodes.PLN);
        if (_in.AdvanceExchangeRate is { } rate) Text("KursWalutyZ", "Kurs waluty", Plain(rate));
    }

    private void Line(Fa3Line line)
    {
        var name = "FaWiersz " + line.Number;
        var number = line.Number.ToString(CultureInfo.InvariantCulture);
        if (_out.TradeLineItems.Any(l => l.AssociatedDocument.LineID == number))
        {
            number = "L" + (_out.TradeLineItems.Count + 1);
            Note(Changed, name, $"The line number occurs twice. The second line got the number {number}.");
        }
        var known = Fa3Codes.Units.FirstOrDefault(u => string.Equals(u.Text, line.Unit?.Trim(), StringComparison.OrdinalIgnoreCase)
            || string.Equals(u.Text.TrimEnd('.'), line.Unit?.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase));
        var unit = known.Text is not null ? known.Code : Code<QuantityCodes>(line.Unit) ?? QuantityCodes.C62;
        if (known.Text is null && Code<QuantityCodes>(line.Unit) is null)
            Note(Assumed, name + "/P_8A", Has(line.Unit) ? $"The unit '{line.Unit}' has no known code. C62 (one) was used." : "The line has no unit. C62 (one) was used.");

        // A line before the correction counts the other way round.
        var sign = line.IsBeforeCorrection ? -_sign : _sign;
        if (line.IsBeforeCorrection) Note(Changed, name + "/StanPrzed", "The line shows the state before the correction. Its quantity and amount got the opposite sign.");
        var quantity = line.Quantity ?? 1;
        if (line.Quantity is null) Note(Assumed, name + "/P_8B", "The line has no quantity. 1 was used.");
        var net = line.NetAmount;
        if (net is null && line.GrossAmount is { } gross)
        {
            net = line.VatRate is { } r && Tax(r) is { Percent: > 0 } t ? decimal.Round(gross / (1 + t.Percent / 100), 2, MidpointRounding.AwayFromZero) : gross;
            Note(Changed, name + "/P_11A", $"The line has a gross amount only. The net amount {Plain(net.Value)} was calculated from it.");
        }
        else Unmapped(name + "/P_11A", line.GrossAmount is { } g ? Plain(g) : null, "EN 16931 states net amounts.");
        if (net is null) Note(Missing, name + "/P_11", "The line has no amount.");
        var price = line.NetPrice;
        if (price is null)
        {
            price = quantity == 0 ? 0 : ((net ?? 0) + (line.Discount ?? 0)) / quantity;
            price = decimal.Round(price.Value, 8, MidpointRounding.AwayFromZero);
            Note(Assumed, name + "/P_9A", $"The line has no net price. {Plain(price.Value)} was calculated from the amount.");
        }
        Unmapped(name + "/P_9B", line.GrossPrice is { } gp ? Plain(gp) : null, "EN 16931 states net prices.");

        var margin = _in.Margin != Fa3Margin.None && line.VatRate is null && line.OneStopShopRate is null;
        var (category, percent) = line.OneStopShopRate is { } foreign ? (TaxCategoryCodes.S, foreign)
            : margin ? (TaxCategoryCodes.E, 0m) : Tax(line.VatRate?.Trim() ?? "");
        if (line.VatRate is null && line.OneStopShopRate is null && !margin) Note(Missing, name + "/P_12", "The line has no VAT rate.");
        var title = line.Name;
        if (!Has(title))
        {
            title = "-";
            Note(Missing, name + "/P_7", "The line has no name.");
        }
        var item = _out.AddTradeLineItem(number, title, price.Value, unit, billedQuantity: sign * quantity,
            lineTotalAmount: sign * net, taxType: TaxTypes.VAT, categoryCode: category, taxPercent: percent,
            id: Has(line.Gtin) ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, line.Gtin) : null, sellerAssignedID: line.SellerCode ?? "");
        item.ActualDeliveryDate = line.SupplyDate;
        if (line.Discount is { } discount && discount != 0) item.AddSpecifiedTradeAllowance(_out.Currency, null, sign * discount, "Rabat");
        if (Has(line.Cn))
        {
            item.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, classCode: line.Cn);
            Note(Changed, name + "/CN", "The code of the combined nomenclature was written with the list id HS.");
        }
        foreach (var (element, label, value) in new[]
        {
            ("UU_ID", "UU_ID", line.UniqueId), ("PKWiU", "PKWiU", line.Pkwiu), ("PKOB", "PKOB", line.Pkob), ("GTU", "GTU", line.Gtu),
            ("Procedura", "Procedura", line.Procedure), ("KwotaAkcyzy", "Kwota akcyzy", line.ExciseAmount is { } x ? Plain(sign * x) : null),
            ("P_12_Zal_15", "Załącznik nr 15", line.IsAnnex15 ? "tak" : null), ("KursWaluty", "Kurs waluty", line.ExchangeRate is { } k ? Plain(k) : null),
            ("P_11Vat", "Kwota podatku", line.TaxAmount is { } v ? Plain(sign * v) : null),
        })
        {
            if (!Has(value)) continue;
            item.AddApplicableProductCharacteristic(label, value);
            Note(Changed, name + "/" + element, "Written as a characteristic of the item.");
        }
        foreach (var d in _in.Descriptions.Where(d => d.Line == line.Number && item.AssociatedDocument.LineID == line.Number.ToString(CultureInfo.InvariantCulture)))
            item.AddApplicableProductCharacteristic(d.Key ?? "Opis", d.Value ?? "");
    }

    private void Totals()
    {
        var net = _sign * _in.VatTotals.Sum(t => t.Net ?? 0);
        var tax = _sign * _in.VatTotals.Sum(t => t.Tax ?? 0);
        var lines = _out.TradeLineItems.Sum(l => l.LineTotalAmount ?? 0);
        if (_in.Total is null) Note(Missing, "P_15", "The invoice has no total amount.");
        var total = _sign * (_in.Total ?? net + tax);
        if (total != net + tax)
            Note(Changed, "P_15", $"The total {Plain(total)} is not the sum of net amounts and tax ({Plain(net + tax)}). EN 16931 asks for that sum, so rules will report it.");
        if (lines != net)
            Note(Changed, "FaWiersz", $"The lines add up to {Plain(lines)}, the net totals to {Plain(net)}. EN 16931 asks for the same sum, so rules will report it.");

        decimal paid = 0, rounding = 0;
        if (_in.Payment is { } p)
        {
            if (p.PaidOn is { } on)
            {
                paid = total;
                Text("DataZaplaty", "Zapłacono", Day(on));
            }
            else
                foreach (var part in p.PartialPayments)
                {
                    paid += _sign * (part.Amount ?? 0);
                    Text("ZaplataCzesciowa", "Zapłacono", Join(" ", part.Date is { } day ? Day(day) : null, Plain(_sign * (part.Amount ?? 0)), MethodText(part.Method, part.OtherMethod)));
                }
        }
        if (_in.Settlement is { } s)
        {
            foreach (var d in s.Deductions)
            {
                if (d.Reason == "Zaokrąglenie") rounding -= _sign * (d.Amount ?? 0);
                else
                {
                    paid += _sign * (d.Amount ?? 0);
                    Text("Odliczenia", "Odliczenie", Join(" ", d.Amount is { } a ? Plain(_sign * a) : null, d.Reason));
                    Note(Assumed, "Odliczenia", "The deduction was counted as amount already paid.");
                }
            }
            foreach (var c in s.Charges)
            {
                rounding += _sign * (c.Amount ?? 0);
                if (c.Reason == "Zaokrąglenie") continue;
                Text("Obciazenia", "Obciążenie", Join(" ", c.Amount is { } a ? Plain(_sign * a) : null, c.Reason));
                Note(Assumed, "Obciazenia", "The addition was counted as rounding amount, the only field after the total in EN 16931.");
            }
            if (s.Overpaid is { } over) Text("DoRozliczenia", "Do rozliczenia", Plain(_sign * over));
            Sum("SumaObciazen", s.ChargeTotal, s.Charges);
            Sum("SumaOdliczen", s.DeductionTotal, s.Deductions);
        }
        if (_in.Payment is { PartialPaymentsCoverAll: true, PaidOn: null } && paid != total)
            Unmapped("ZnacznikZaplatyCzesciowej", "1", $"It says that everything is paid, but the payments add up to {Plain(paid)} of {Plain(total)}.");
        _out.SetTotals(lines, 0, 0, net, tax, total, paid, total - paid + rounding, rounding == 0 ? null : rounding);
        if (_in.Settlement?.AmountDue is { } due && _sign * due != total - paid + rounding)
            Unmapped("DoZaplaty", Plain(due), $"The amount due was calculated: {Plain(total - paid + rounding)}.");
    }

    private void Sum(string element, decimal? stated, List<Fa3SettlementItem> items)
    {
        var sum = items.Sum(i => i.Amount ?? 0);
        if (stated is { } value && value != sum) Unmapped(element, Plain(value), $"It is not the sum of the single amounts, which is {Plain(sum)}.");
    }

    private static string MethodText(int? method, string? other) => method switch
    {
        1 => "gotówka", 2 => "karta", 3 => "bon", 4 => "czek", 5 => "kredyt", 6 => "przelew", 7 => "mobilna", _ => other ?? "",
    };

    private void Payment()
    {
        if (_in.Payment is not { } p) return;
        if ((p.Method ?? (object?)p.OtherMethod) is not null)
            _out.SetPaymentMeans(p.Method switch
            {
                1 => PaymentMeansTypeCodes.InCash,
                2 => PaymentMeansTypeCodes.BankCard,
                4 => PaymentMeansTypeCodes.Cheque,
                6 => PaymentMeansTypeCodes.CreditTransferNonSEPA,
                7 => PaymentMeansTypeCodes.OnlinePaymentService,
                _ => PaymentMeansTypeCodes.InstrumentNotDefined,
            }, MethodText(p.Method, p.OtherMethod));
        if (p.Method is 3 or 5) Note(Changed, "FormaPlatnosci", "EN 16931 has no code for it. It is stated in words.");
        foreach (var due in p.DueDates)
        {
            var text = Join(" ", due.Count?.ToString(CultureInfo.InvariantCulture), due.Unit, due.StartingEvent);
            _out.AddTradePaymentTerms(text.Length > 0 ? text : null, due.Date);
        }
        if (p.DueDates.Count > 1) Note(Changed, "TerminPlatnosci", "There are several due dates. EN 16931 has one, only the EXTENDED profile of Factur-X has more.");
        if ((p.CashDiscount ?? p.CashDiscountTerms) is not null)
        {
            _out.AddTradePaymentTerms("Skonto: " + Join(", ", p.CashDiscount, p.CashDiscountTerms));
            Note(Changed, "Skonto", "Written as payment terms in words.");
        }
        foreach (var a in p.Accounts.Concat(p.FactorAccounts))
        {
            var number = a.Number?.Replace(" ", "");
            // A Polish account number of 26 digits is an IBAN without its country code.
            if (number is { Length: 26 } && number.All(char.IsDigit)) number = "PL" + number;
            _out.AddCreditorFinancialAccount(number, a.Swift, bankName: a.BankName, name: a.Description);
            if (a.BankOwnAccount is { } own) Unmapped("RachunekWlasnyBanku", own.ToString(CultureInfo.InvariantCulture));
        }
        if (p.FactorAccounts.Count > 0 && _out.Payee is null) Note(Changed, "RachunekBankowyFaktora", "The invoice has an account of a factor, but does not name the factor as third party.");
        Text("LinkDoPlatnosci", "Link do płatności", p.PaymentLink);
        Text("IPKSeF", "IPKSeF", p.KsefPaymentId);
    }

    private void References()
    {
        foreach (var wz in _in.WarehouseDocuments)
        {
            if (_out.DeliveryNoteReferencedDocument is null) _out.SetDeliveryNoteReferenceDocument(wz);
            else Text("WZ", "WZ", wz);
        }
        if (_in.Correction is { } c)
        {
            foreach (var i in c.Invoices)
            {
                _out.AddInvoiceReferencedDocument(i.Number, i.IssueDate);
                Text("NrKSeFFaKorygowanej", "Numer KSeF faktury " + i.Number, i.KsefNumber);
            }
            Text("PrzyczynaKorekty", "Przyczyna korekty", c.Reason);
            Text("OkresFaKorygowanej", "Okres faktury korygowanej", c.Period);
            Text("NrFaKorygowany", "Poprawny numer faktury korygowanej", c.RightNumber);
            if (c.Effect is { } effect) Unmapped("TypKorekty", effect.ToString(CultureInfo.InvariantCulture));
            foreach (var party in c.BuyersBefore.Prepend(c.SellerBefore!).Where(p => p is not null))
            {
                var element = party == c.SellerBefore ? "Podmiot1K" : "Podmiot2K";
                Text(element, "Dane przed korektą", Whole(party));
                Rest(element, party);
            }
            if (c.TotalBefore is { } before) Text("P_15ZK", "Kwota przed korektą", Plain(before));
            if (c.ExchangeRateBefore is { } rate) Text("KursWalutyZK", "Kurs waluty przed korektą", Plain(rate));
        }
        foreach (var a in _in.AdvanceInvoices)
            _out.AddInvoiceReferencedDocument(a.KsefNumber ?? a.Number, null, InvoiceType.PrepaymentInvoice);
        foreach (var part in _in.PartialAdvances)
            Text("ZaliczkaCzesciowa", "Zaliczka", Join(" ", part.Date is { } d ? Day(d) : null, part.Amount is { } a ? Plain(_sign * a) : null, part.ExchangeRate is { } r ? "kurs " + Plain(r) : null));
        if (_in.Order is { } order)
        {
            Text("Zamowienie", "Wartość zamówienia", order.Value is { } value ? Plain(_sign * value) : null);
            foreach (var l in order.Lines)
            {
                var sign = l.IsBeforeCorrection ? -_sign : _sign;
                Text("ZamowienieWiersz " + l.Number, "Pozycja zamówienia " + l.Number, Join(", ", l.Name, Join(" ", l.Quantity is { } q ? Plain(sign * q) : null, l.Unit),
                    Labelled("cena", l.NetPrice is { } np ? Plain(np) : null), Labelled("netto", l.NetAmount is { } na ? Plain(sign * na) : null), Labelled("VAT", l.VatRate ?? (l.OneStopShopRate is { } foreign ? Plain(foreign) : null)),
                    Labelled("kwota VAT", l.TaxAmount is { } ta ? Plain(sign * ta) : null), Labelled("UU_ID", l.UniqueId), Labelled("indeks", l.SellerCode), Labelled("GTIN", l.Gtin),
                    Labelled("PKWiU", l.Pkwiu), Labelled("CN", l.Cn), Labelled("PKOB", l.Pkob), l.Gtu, l.Procedure, Labelled("akcyza", l.ExciseAmount is { } ea ? Plain(sign * ea) : null),
                    l.IsAnnex15 ? "załącznik nr 15" : null, l.IsBeforeCorrection ? "stan przed korektą" : null));
            }
        }
        if (_in.Terms is not { } t) return;
        for (var i = 0; i < t.Orders.Count; i++)
        {
            if (i == 0) _out.SetBuyerOrderReferenceDocument(t.Orders[0].Number ?? "", t.Orders[0].Date);
            else Text("Zamowienia", "Zamówienie", Join(" ", t.Orders[i].Number, t.Orders[i].Date is { } d ? Day(d) : null));
        }
        for (var i = 0; i < t.Contracts.Count; i++)
        {
            if (i == 0) _out.SetContractReferencedDocument(t.Contracts[0].Number ?? "", t.Contracts[0].Date);
            else Text("Umowy", "Umowa", Join(" ", t.Contracts[i].Number, t.Contracts[i].Date is { } d ? Day(d) : null));
        }
        foreach (var batch in t.BatchNumbers) Text("NrPartiiTowaru", "Numer partii", batch);
        _out.ApplicableTradeDeliveryTermsCode = Code<TradeDeliveryTermCodes>(t.DeliveryTerms);
        if (_out.ApplicableTradeDeliveryTermsCode is null) Text("WarunkiDostawy", "Warunki dostawy", t.DeliveryTerms);
        if (t.AgreedRate is { } agreed) Text("KursUmowny", "Kurs umowny", Plain(agreed) + " " + t.AgreedCurrency);
        if (t.ChainIntermediary) Unmapped("PodmiotPosredniczacy", "1");
    }
}
