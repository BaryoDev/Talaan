using System.Globalization;
using System.Xml.Linq;

namespace EveryInvoice.Ksef;

/// <summary>The FA(3) file: every element the model covers, in the order of the schema.</summary>
internal static class Fa3Xml
{
    public const string Namespace = "http://crd.gov.pl/wzor/2025/06/25/13775/";
    public static readonly XNamespace Ns = Namespace;

    private static readonly (Fa3VatGroup Group, string Net, string? Tax, string? TaxInPln)[] Totals =
    {
        (Fa3VatGroup.Standard, "P_13_1", "P_14_1", "P_14_1W"),
        (Fa3VatGroup.Reduced, "P_13_2", "P_14_2", "P_14_2W"),
        (Fa3VatGroup.SuperReduced, "P_13_3", "P_14_3", "P_14_3W"),
        (Fa3VatGroup.TaxiFlatRate, "P_13_4", "P_14_4", "P_14_4W"),
        (Fa3VatGroup.OneStopShop, "P_13_5", "P_14_5", null),
        (Fa3VatGroup.ZeroDomestic, "P_13_6_1", null, null),
        (Fa3VatGroup.ZeroIntraCommunity, "P_13_6_2", null, null),
        (Fa3VatGroup.ZeroExport, "P_13_6_3", null, null),
        (Fa3VatGroup.Exempt, "P_13_7", null, null),
        (Fa3VatGroup.OutsidePoland, "P_13_8", null, null),
        (Fa3VatGroup.EuServices, "P_13_9", null, null),
        (Fa3VatGroup.ReverseCharge, "P_13_10", null, null),
        (Fa3VatGroup.Margin, "P_13_11", null, null),
    };

    private static readonly (Fa3Margin Margin, string Name)[] Margins =
    {
        (Fa3Margin.Travel, "P_PMarzy_2"),
        (Fa3Margin.SecondHand, "P_PMarzy_3_1"),
        (Fa3Margin.Art, "P_PMarzy_3_2"),
        (Fa3Margin.Antiques, "P_PMarzy_3_3"),
    };

    public static void Map(Fa3Node n, Fa3Invoice x)
    {
        n.Group("Naglowek", true, h =>
        {
            h.Group("KodFormularza", true, k =>
            {
                k.Attribute("kodSystemowy", "FA (3)");
                k.Attribute("wersjaSchemy", "1-0E");
                k.Content("FA");
            });
            h.Text("WariantFormularza", "3");
            var created = h.Text("DataWytworzeniaFa", x.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            if (h.Reading && DateTimeOffset.TryParse(created, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) x.CreatedAt = at;
            x.SystemInfo = h.Text("SystemInfo", x.SystemInfo);
        });
        x.Seller = n.Child("Podmiot1", x.Seller, Seller) ?? new Fa3Party();
        x.Buyer = n.Child("Podmiot2", x.Buyer, (b, p) =>
        {
            Buyer(b, p);
            x.BuyerIsLocalAuthorityUnit = b.YesNo("JST", x.BuyerIsLocalAuthorityUnit);
            x.BuyerIsVatGroupMember = b.YesNo("GV", x.BuyerIsVatGroupMember);
        }) ?? new Fa3Party();
        n.List("Podmiot3", x.ThirdParties, ThirdParty);
        x.AuthorisedParty = n.Child("PodmiotUpowazniony", x.AuthorisedParty, (a, p) =>
        {
            p.Eori = a.Text("NrEORI", p.Eori);
            a.Group("DaneIdentyfikacyjne", true, d => Identity(d, p, seller: true));
            p.Address = a.Child("Adres", p.Address, Address);
            p.PostalAddress = a.Child("AdresKoresp", p.PostalAddress, Address);
            a.List("DaneKontaktowe", p.Contacts, (c, v) =>
            {
                v.Email = c.Text("EmailPU", v.Email);
                v.Phone = c.Text("TelefonPU", v.Phone);
            });
            p.Role = a.Whole("RolaPU", p.Role);
        });
        n.Group("Fa", true, f => Body(f, x));
        n.Group("Stopka", x.FooterTexts.Count > 0 || x.Registers.Count > 0, s =>
        {
            var texts = x.FooterTexts.Select(t => new Holder { Text = t }).ToList();
            s.List("Informacje", texts, (i, t) => t.Text = i.Text("StopkaFaktury", t.Text));
            if (s.Reading) x.FooterTexts.AddRange(texts.Select(t => t.Text ?? "").Where(t => t.Length > 0));
            s.List("Rejestry", x.Registers, (r, v) =>
            {
                v.FullName = r.Text("PelnaNazwa", v.FullName);
                v.Krs = r.Text("KRS", v.Krs);
                v.Regon = r.Text("REGON", v.Regon);
                v.Bdo = r.Text("BDO", v.Bdo);
            });
        });
    }

    private sealed class Holder { public string? Text; }

    private static void Seller(Fa3Node n, Fa3Party p)
    {
        p.VatPrefix = n.Text("PrefiksPodatnika", p.VatPrefix);
        p.Eori = n.Text("NrEORI", p.Eori);
        n.Group("DaneIdentyfikacyjne", true, d => Identity(d, p, seller: true));
        p.Address = n.Child("Adres", p.Address, Address);
        p.PostalAddress = n.Child("AdresKoresp", p.PostalAddress, Address);
        n.List("DaneKontaktowe", p.Contacts, Contact);
        p.Status = n.Whole("StatusInfoPodatnika", p.Status);
    }

    private static void Buyer(Fa3Node n, Fa3Party p)
    {
        p.Eori = n.Text("NrEORI", p.Eori);
        n.Group("DaneIdentyfikacyjne", true, d => Identity(d, p, seller: false));
        p.Address = n.Child("Adres", p.Address, Address);
        p.PostalAddress = n.Child("AdresKoresp", p.PostalAddress, Address);
        n.List("DaneKontaktowe", p.Contacts, Contact);
        p.CustomerNumber = n.Text("NrKlienta", p.CustomerNumber);
        p.BuyerKey = n.Text("IDNabywcy", p.BuyerKey);
    }

    private static void ThirdParty(Fa3Node n, Fa3ThirdParty p)
    {
        p.BuyerKey = n.Text("IDNabywcy", p.BuyerKey);
        p.Eori = n.Text("NrEORI", p.Eori);
        n.Group("DaneIdentyfikacyjne", true, d => Identity(d, p, seller: false));
        p.Address = n.Child("Adres", p.Address, Address);
        p.PostalAddress = n.Child("AdresKoresp", p.PostalAddress, Address);
        n.List("DaneKontaktowe", p.Contacts, Contact);
        p.Role = n.Whole("Rola", p.Role);
        n.Mark("RolaInna", p.Role is null && p.OtherRole is not null);
        p.OtherRole = n.Text("OpisRoli", p.Role is null ? p.OtherRole : null);
        p.Share = n.Number("Udzial", p.Share, 6);
        p.CustomerNumber = n.Text("NrKlienta", p.CustomerNumber);
    }

    // The schema wants one kind of number. The first that is there wins.
    private static void Identity(Fa3Node n, Fa3Party p, bool seller)
    {
        if (n.Reading || p.Nip is not null || seller) p.Nip = n.Text("NIP", p.Nip);
        if (!seller && (n.Reading || p.Nip is null))
        {
            if (n.Reading || p.InternalId is not null) p.InternalId = n.Text("IDWew", p.InternalId);
            if (n.Reading || (p.InternalId is null && p.EuVatNumber is not null))
            {
                p.EuVatPrefix = n.Text("KodUE", p.EuVatPrefix);
                p.EuVatNumber = n.Text("NrVatUE", p.EuVatNumber);
            }
            if (n.Reading || (p.InternalId is null && p.EuVatNumber is null && p.OtherId is not null))
            {
                p.OtherIdCountry = n.Text("KodKraju", p.OtherIdCountry);
                p.OtherId = n.Text("NrID", p.OtherId);
            }
            n.Mark("BrakID", p.InternalId is null && p.EuVatNumber is null && p.OtherId is null);
        }
        p.Name = n.Text("Nazwa", p.Name);
    }

    private static void Address(Fa3Node n, Fa3Address a)
    {
        a.Country = n.Text("KodKraju", a.Country);
        a.Line1 = n.Text("AdresL1", a.Line1);
        a.Line2 = n.Text("AdresL2", a.Line2);
        a.Gln = n.Text("GLN", a.Gln);
    }

    private static void Contact(Fa3Node n, Fa3Contact c)
    {
        c.Email = n.Text("Email", c.Email);
        c.Phone = n.Text("Telefon", c.Phone);
    }

    private static void Body(Fa3Node n, Fa3Invoice x)
    {
        x.Currency = n.Text("KodWaluty", x.Currency) ?? "";
        x.IssueDate = n.Date("P_1", x.IssueDate);
        x.IssuePlace = n.Text("P_1M", x.IssuePlace);
        x.Number = n.Text("P_2", x.Number);
        n.Texts("WZ", x.WarehouseDocuments);
        x.SupplyDate = n.Date("P_6", x.SupplyDate);
        n.Group("OkresFa", x.SupplyDate is null && (x.PeriodStart ?? x.PeriodEnd) is not null, p =>
        {
            x.PeriodStart = p.Date("P_6_Od", x.PeriodStart);
            x.PeriodEnd = p.Date("P_6_Do", x.PeriodEnd);
        });
        foreach (var (group, net, tax, pln) in Totals)
        {
            var total = n.Reading ? new Fa3VatTotal { Group = group } : x.VatTotals.FirstOrDefault(t => t.Group == group);
            if (total is null) continue;
            total.Net = n.Number(net, total.Net);
            if (tax is not null) total.Tax = n.Number(tax, total.Tax);
            if (pln is not null) total.TaxInPln = n.Number(pln, total.TaxInPln);
            if (n.Reading && (total.Net ?? total.Tax ?? total.TaxInPln) is not null) x.VatTotals.Add(total);
        }
        x.Total = n.Number("P_15", x.Total);
        x.AdvanceExchangeRate = n.Number("KursWalutyZ", x.AdvanceExchangeRate, 6);
        n.Group("Adnotacje", true, a => Annotations(a, x));
        var kind = n.Text("RodzajFaktury", x.Kind.ToString());
        if (n.Reading)
            x.Kind = Enum.TryParse(kind?.Trim(), out Fa3Kind k) ? k : throw new FormatException($"Unknown invoice kind '{kind}' in RodzajFaktury.");
        Correction(n, x);
        n.List("ZaliczkaCzesciowa", x.PartialAdvances, (z, v) =>
        {
            v.Date = z.Date("P_6Z", v.Date);
            v.Amount = z.Number("P_15Z", v.Amount);
            v.ExchangeRate = z.Number("KursWalutyZW", v.ExchangeRate, 6);
        });
        x.CashRegisterSale = n.Mark("FP", x.CashRegisterSale);
        x.RelatedParties = n.Mark("TP", x.RelatedParties);
        n.List("DodatkowyOpis", x.Descriptions, (d, v) =>
        {
            v.Line = d.Whole("NrWiersza", v.Line);
            v.Key = d.Text("Klucz", v.Key);
            v.Value = d.Text("Wartosc", v.Value);
        });
        n.List("FakturaZaliczkowa", x.AdvanceInvoices, (z, v) =>
        {
            z.Mark("NrKSeFZN", v.KsefNumber is null);
            v.Number = z.Text("NrFaZaliczkowej", v.KsefNumber is null ? v.Number : null);
            v.KsefNumber = z.Text("NrKSeFFaZaliczkowej", v.KsefNumber);
        });
        x.ExciseRefund = n.Mark("ZwrotAkcyzy", x.ExciseRefund);
        n.List("FaWiersz", x.Lines, Line);
        x.Settlement = n.Child("Rozliczenie", x.Settlement, Settlement);
        x.Payment = n.Child("Platnosc", x.Payment, Payment);
        x.Terms = n.Child("WarunkiTransakcji", x.Terms, Terms);
        x.Order = n.Child("Zamowienie", x.Order, (z, v) =>
        {
            v.Value = z.Number("WartoscZamowienia", v.Value);
            z.List("ZamowienieWiersz", v.Lines, OrderLine);
        });
    }

    private static void Annotations(Fa3Node n, Fa3Invoice x)
    {
        x.CashMethod = n.YesNo("P_16", x.CashMethod);
        x.SelfBilling = n.YesNo("P_17", x.SelfBilling);
        x.ReverseCharge = n.YesNo("P_18", x.ReverseCharge);
        x.SplitPayment = n.YesNo("P_18A", x.SplitPayment);
        n.Group("Zwolnienie", true, z =>
        {
            var exempt = z.Mark("P_19", x.Exemption is not null);
            if (z.Reading) x.Exemption = exempt ? new Fa3Exemption() : null;
            if (x.Exemption is { } e)
            {
                e.PolishLaw = z.Text("P_19A", e.PolishLaw);
                e.EuDirective = z.Text("P_19B", e.PolishLaw is null ? e.EuDirective : null);
                e.OtherBasis = z.Text("P_19C", e.PolishLaw is null && e.EuDirective is null ? e.OtherBasis : null);
            }
            z.Mark("P_19N", x.Exemption is null);
        });
        n.Group("NoweSrodkiTransportu", true, z => z.Mark("P_22N", true));
        x.SimplifiedTriangulation = n.YesNo("P_23", x.SimplifiedTriangulation);
        n.Group("PMarzy", true, z =>
        {
            z.Mark("P_PMarzy", x.Margin != Fa3Margin.None);
            foreach (var (margin, name) in Margins)
                if (z.Mark(name, x.Margin == margin)) x.Margin = margin;
            z.Mark("P_PMarzyN", x.Margin == Fa3Margin.None);
        });
    }

    private static void Correction(Fa3Node n, Fa3Invoice x)
    {
        // These elements stand directly in Fa. The model puts them in an object of their own.
        var c = x.Correction ?? (n.Reading ? new Fa3Correction() : null);
        if (c is null) return;
        c.Reason = n.Text("PrzyczynaKorekty", c.Reason);
        c.Effect = n.Whole("TypKorekty", c.Effect);
        n.List("DaneFaKorygowanej", c.Invoices, (d, v) =>
        {
            v.IssueDate = d.Date("DataWystFaKorygowanej", v.IssueDate);
            v.Number = d.Text("NrFaKorygowanej", v.Number);
            d.Mark("NrKSeF", v.KsefNumber is not null);
            v.KsefNumber = d.Text("NrKSeFFaKorygowanej", v.KsefNumber);
            d.Mark("NrKSeFN", v.KsefNumber is null);
        });
        c.Period = n.Text("OkresFaKorygowanej", c.Period);
        c.RightNumber = n.Text("NrFaKorygowany", c.RightNumber);
        c.SellerBefore = n.Child("Podmiot1K", c.SellerBefore, (p, v) =>
        {
            v.VatPrefix = p.Text("PrefiksPodatnika", v.VatPrefix);
            p.Group("DaneIdentyfikacyjne", true, d => Identity(d, v, seller: true));
            v.Address = p.Child("Adres", v.Address, Address);
        });
        n.List("Podmiot2K", c.BuyersBefore, (p, v) =>
        {
            p.Group("DaneIdentyfikacyjne", true, d => Identity(d, v, seller: false));
            v.Address = p.Child("Adres", v.Address, Address);
            v.BuyerKey = p.Text("IDNabywcy", v.BuyerKey);
        });
        c.TotalBefore = n.Number("P_15ZK", c.TotalBefore);
        c.ExchangeRateBefore = n.Number("KursWalutyZK", c.ExchangeRateBefore, 6);
        if (n.Reading && c.Invoices.Count > 0) x.Correction = c;
    }

    private static void Line(Fa3Node n, Fa3Line l)
    {
        l.Number = n.Whole("NrWierszaFa", l.Number) ?? 0;
        l.UniqueId = n.Text("UU_ID", l.UniqueId);
        l.SupplyDate = n.Date("P_6A", l.SupplyDate);
        l.Name = n.Text("P_7", l.Name);
        l.SellerCode = n.Text("Indeks", l.SellerCode);
        l.Gtin = n.Text("GTIN", l.Gtin);
        l.Pkwiu = n.Text("PKWiU", l.Pkwiu);
        l.Cn = n.Text("CN", l.Cn);
        l.Pkob = n.Text("PKOB", l.Pkob);
        l.Unit = n.Text("P_8A", l.Unit);
        l.Quantity = n.Number("P_8B", l.Quantity, 6);
        l.NetPrice = n.Number("P_9A", l.NetPrice, 8);
        l.GrossPrice = n.Number("P_9B", l.GrossPrice, 8);
        l.Discount = n.Number("P_10", l.Discount, 8);
        l.NetAmount = n.Number("P_11", l.NetAmount);
        l.GrossAmount = n.Number("P_11A", l.GrossAmount);
        l.TaxAmount = n.Number("P_11Vat", l.TaxAmount);
        l.VatRate = n.Text("P_12", l.VatRate);
        l.OneStopShopRate = n.Number("P_12_XII", l.OneStopShopRate, 6);
        l.IsAnnex15 = n.Mark("P_12_Zal_15", l.IsAnnex15);
        l.ExciseAmount = n.Number("KwotaAkcyzy", l.ExciseAmount);
        l.Gtu = n.Text("GTU", l.Gtu);
        l.Procedure = n.Text("Procedura", l.Procedure);
        l.ExchangeRate = n.Number("KursWaluty", l.ExchangeRate, 6);
        l.IsBeforeCorrection = n.Mark("StanPrzed", l.IsBeforeCorrection);
    }

    private static void OrderLine(Fa3Node n, Fa3Line l)
    {
        l.Number = n.Whole("NrWierszaZam", l.Number) ?? 0;
        l.UniqueId = n.Text("UU_IDZ", l.UniqueId);
        l.Name = n.Text("P_7Z", l.Name);
        l.SellerCode = n.Text("IndeksZ", l.SellerCode);
        l.Gtin = n.Text("GTINZ", l.Gtin);
        l.Pkwiu = n.Text("PKWiUZ", l.Pkwiu);
        l.Cn = n.Text("CNZ", l.Cn);
        l.Pkob = n.Text("PKOBZ", l.Pkob);
        l.Unit = n.Text("P_8AZ", l.Unit);
        l.Quantity = n.Number("P_8BZ", l.Quantity, 6);
        l.NetPrice = n.Number("P_9AZ", l.NetPrice, 8);
        l.NetAmount = n.Number("P_11NettoZ", l.NetAmount);
        l.TaxAmount = n.Number("P_11VatZ", l.TaxAmount);
        l.VatRate = n.Text("P_12Z", l.VatRate);
        l.OneStopShopRate = n.Number("P_12Z_XII", l.OneStopShopRate, 6);
        l.IsAnnex15 = n.Mark("P_12Z_Zal_15", l.IsAnnex15);
        l.Gtu = n.Text("GTUZ", l.Gtu);
        l.Procedure = n.Text("ProceduraZ", l.Procedure);
        l.ExciseAmount = n.Number("KwotaAkcyzyZ", l.ExciseAmount);
        l.IsBeforeCorrection = n.Mark("StanPrzedZ", l.IsBeforeCorrection);
    }

    private static void Settlement(Fa3Node n, Fa3Settlement s)
    {
        n.List("Obciazenia", s.Charges, Item);
        s.ChargeTotal = n.Number("SumaObciazen", s.ChargeTotal);
        n.List("Odliczenia", s.Deductions, Item);
        s.DeductionTotal = n.Number("SumaOdliczen", s.DeductionTotal);
        s.AmountDue = n.Number("DoZaplaty", s.AmountDue);
        s.Overpaid = n.Number("DoRozliczenia", s.AmountDue is null ? s.Overpaid : null);

        static void Item(Fa3Node i, Fa3SettlementItem v)
        {
            v.Amount = i.Number("Kwota", v.Amount);
            v.Reason = i.Text("Powod", v.Reason);
        }
    }

    private static void Payment(Fa3Node n, Fa3Payment p)
    {
        n.Mark("Zaplacono", p.PaidOn is not null);
        p.PaidOn = n.Date("DataZaplaty", p.PaidOn);
        var partial = n.Text("ZnacznikZaplatyCzesciowej", p.PaidOn is null && p.PartialPayments.Count > 0 ? p.PartialPaymentsCoverAll ? "2" : "1" : null);
        if (n.Reading) p.PartialPaymentsCoverAll = partial?.Trim() == "2";
        n.List("ZaplataCzesciowa", p.PartialPayments, (z, v) =>
        {
            v.Amount = z.Number("KwotaZaplatyCzesciowej", v.Amount);
            v.Date = z.Date("DataZaplatyCzesciowej", v.Date);
            (v.Method, v.OtherMethod) = Method(z, v.Method, v.OtherMethod);
        });
        n.List("TerminPlatnosci", p.DueDates, (t, v) =>
        {
            v.Date = t.Date("Termin", v.Date);
            t.Group("TerminOpis", (v.Unit ?? v.StartingEvent) is not null, o =>
            {
                v.Count = o.Whole("Ilosc", v.Count);
                v.Unit = o.Text("Jednostka", v.Unit);
                v.StartingEvent = o.Text("ZdarzeniePoczatkowe", v.StartingEvent);
            });
        });
        (p.Method, p.OtherMethod) = Method(n, p.Method, p.OtherMethod);
        n.List("RachunekBankowy", p.Accounts, Account);
        n.List("RachunekBankowyFaktora", p.FactorAccounts, Account);
        n.Group("Skonto", (p.CashDiscountTerms ?? p.CashDiscount) is not null, s =>
        {
            p.CashDiscountTerms = s.Text("WarunkiSkonta", p.CashDiscountTerms);
            p.CashDiscount = s.Text("WysokoscSkonta", p.CashDiscount);
        });
        p.PaymentLink = n.Text("LinkDoPlatnosci", p.PaymentLink);
        p.KsefPaymentId = n.Text("IPKSeF", p.KsefPaymentId);
    }

    private static (int?, string?) Method(Fa3Node n, int? method, string? other)
    {
        method = n.Whole("FormaPlatnosci", method);
        n.Mark("PlatnoscInna", method is null && other is not null);
        return (method, n.Text("OpisPlatnosci", method is null ? other : null));
    }

    private static void Account(Fa3Node n, Fa3BankAccount a)
    {
        a.Number = n.Text("NrRB", a.Number);
        a.Swift = n.Text("SWIFT", a.Swift);
        a.BankOwnAccount = n.Whole("RachunekWlasnyBanku", a.BankOwnAccount);
        a.BankName = n.Text("NazwaBanku", a.BankName);
        a.Description = n.Text("OpisRachunku", a.Description);
    }

    private static void Terms(Fa3Node n, Fa3Terms t)
    {
        n.List("Umowy", t.Contracts, (u, v) =>
        {
            v.Date = u.Date("DataUmowy", v.Date);
            v.Number = u.Text("NrUmowy", v.Number);
        });
        n.List("Zamowienia", t.Orders, (z, v) =>
        {
            v.Date = z.Date("DataZamowienia", v.Date);
            v.Number = z.Text("NrZamowienia", v.Number);
        });
        n.Texts("NrPartiiTowaru", t.BatchNumbers);
        t.DeliveryTerms = n.Text("WarunkiDostawy", t.DeliveryTerms);
        t.AgreedRate = n.Number("KursUmowny", t.AgreedRate, 6);
        t.AgreedCurrency = n.Text("WalutaUmowna", t.AgreedCurrency);
        t.ChainIntermediary = n.Mark("PodmiotPosredniczacy", t.ChainIntermediary);
    }
}
