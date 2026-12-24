using System.Collections;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Ksef;
using s2industries.ZUGFeRD;

namespace EveryInvoice.Countries.Tests;

/// <summary>The conversion from FA(3) to the normal invoice model, and both ways in a row.</summary>
[TestClass]
public class Fa3WayBackTests
{
    private static readonly Fa3Options Told = new() { CashMethod = false, SplitPayment = false, BuyerIsLocalAuthorityUnit = false, BuyerIsVatGroupMember = false };

    /// <summary>
    /// Sets every property of the FA(3) model, one at a time. Each one must show up in the invoice
    /// or in the notes. The model has places that FA(3) has not, such as a foreign tax number of the
    /// seller. They do not reach the file either and are not counted.
    /// </summary>
    [TestMethod]
    public void NoPropertyIsDroppedInSilence()
    {
        var silent = new List<string>();
        var count = 0;
        foreach (var (path, set) in Fa3ModelTests.Properties(typeof(Fa3Invoice), "", root => root))
        {
            bool? shown = null;
            foreach (var invoice in new[] { Full(), Fa3Samples.Simple() })
            {
                if (path.StartsWith("Buyer.") && path != "Buyer.Nip") invoice.Buyer.Nip = null;
                var (before, file) = (Outcome(invoice), invoice.Text());
                set(invoice);
                if (invoice.Text() != file) shown = shown == true || Outcome(invoice) != before;
            }
            if (shown is null) continue;
            count++;
            if (shown == false) silent.Add(path);
        }
        Console.WriteLine(count + " properties");
        Assert.IsGreaterThan(150, count);
        var unexpected = silent.Except(Irrelevant).ToList();
        Assert.IsEmpty(unexpected, unexpected.Count + " of " + count + "\n" + string.Join("\n", unexpected));
    }

    // The time the file was made says nothing about the invoice. The prefix of a Polish seller is
    // always PL, and the invoice always has it. The country prefixes need a number, which is
    // missing here. The rest is not in FA(3) at this place: the model writes it, the schema refuses it.
    private static readonly string[] Irrelevant =
    {
        "CreatedAt", "Seller.VatPrefix", "ThirdParties.EuVatPrefix", "AuthorisedParty.EuVatPrefix", "AuthorisedParty.OtherIdCountry",
        "ThirdParties.VatPrefix", "ThirdParties.Status", "AuthorisedParty.VatPrefix", "AuthorisedParty.Status", "AuthorisedParty.CustomerNumber",
        "Order.Lines.SupplyDate", "Order.Lines.GrossPrice", "Order.Lines.Discount", "Order.Lines.GrossAmount", "Order.Lines.ExchangeRate",
    };

    // An invoice with one of everything. A share, a role or a currency says nothing until the
    // object it belongs to is there.
    private static Fa3Invoice Full()
    {
        var f = Correction(1);
        f.ThirdParties.Add(new Fa3ThirdParty { OtherRole = "x", OtherId = "1", Name = "P", Address = new Fa3Address { Country = "PL", Line1 = "a", Line2 = "00-950 b" } });
        f.AuthorisedParty = new Fa3AuthorisedParty { Role = 1, Nip = "5260250274", Name = "K", Address = new Fa3Address { Country = "PL", Line1 = "a", Line2 = "00-950 b" } };
        f.Correction!.SellerBefore = new Fa3Party { Nip = "5260250274", Name = "K" };
        f.Correction.BuyersBefore.Add(new Fa3Party { OtherId = "1", Name = "K" });
        f.Terms = new Fa3Terms { AgreedRate = 4.2m };
        return f;
    }

    /// <summary>
    /// A correction that lowers the amount becomes a credit note with the opposite signs. So the
    /// same correction with all differences the other way round must give the same amounts.
    /// </summary>
    [TestMethod]
    public void EveryAmountOfALoweringCorrectionChangesItsSign()
    {
        var raising = Fa3Converter.FromFa3(Correction(1)).Invoice;
        var lowering = Fa3Converter.FromFa3(Correction(-1)).Invoice;
        Assert.AreEqual(InvoiceType.Correction, raising.Type);
        Assert.AreEqual(InvoiceType.CreditNote, lowering.Type);
        raising.Type = lowering.Type;
        var (a, b) = (Dump(raising).Split('\n'), Dump(lowering).Split('\n'));
        Assert.IsEmpty(a.Except(b).Concat(b.Except(a)).ToList(), string.Join("\n", a.Except(b)) + "\n--\n" + string.Join("\n", b.Except(a)));
        Assert.AreEqual(4.5m, lowering.RoundingAmount);
    }

    // Every amount that is a difference, with different values so that no two cancel out.
    private static Fa3Invoice Correction(int sign)
    {
        var f = Fa3Samples.Simple();
        f.Kind = Fa3Kind.KOR;
        f.Currency = "EUR";
        f.Correction = new Fa3Correction { Invoices = { new Fa3CorrectedInvoice { Number = "FV/1", IssueDate = new DateTime(2026, 1, 5) } }, TotalBefore = 500 };
        f.VatTotals.Clear();
        f.VatTotals.Add(new Fa3VatTotal { Group = Fa3VatGroup.Standard, Net = sign * 100, Tax = sign * 23, TaxInPln = sign * 98 });
        f.VatTotals.Add(new Fa3VatTotal { Group = Fa3VatGroup.Exempt, Net = sign * 10 });
        f.Total = sign * 133;
        f.Lines.Clear();
        f.Lines.Add(new Fa3Line { Number = 1, Name = "A", Quantity = sign * 2, NetPrice = 60, Discount = sign * 3, NetAmount = sign * 117, TaxAmount = sign * 26.91m, ExciseAmount = sign * 1.5m, VatRate = "23" });
        f.Lines.Add(new Fa3Line { Number = 2, Name = "B", Quantity = sign, NetPrice = 17, NetAmount = sign * 17, TaxAmount = sign * 3.91m, VatRate = "23", IsBeforeCorrection = true });
        f.Lines.Add(new Fa3Line { Number = 3, Name = "C", Quantity = sign * 4, GrossAmount = sign * 10, VatRate = "zw" });
        f.Payment = new Fa3Payment { PartialPayments = { new Fa3PartialPayment { Amount = sign * 7, Date = new DateTime(2026, 3, 1), Method = 6 } } };
        f.Settlement = new Fa3Settlement
        {
            Charges = { new Fa3SettlementItem { Amount = sign * 5, Reason = "Kaucja" }, new Fa3SettlementItem { Amount = sign * 0.25m, Reason = "Zaokrąglenie" } },
            Deductions = { new Fa3SettlementItem { Amount = sign * 11, Reason = "Potrącenie" }, new Fa3SettlementItem { Amount = sign * 0.75m, Reason = "Zaokrąglenie" } },
            Overpaid = sign * 2,
        };
        f.Order = new Fa3Order { Value = sign * 40, Lines = { new Fa3Line { Number = 1, Name = "Z", Quantity = sign * 3, NetPrice = 9, NetAmount = sign * 27, VatRate = "23" } } };
        f.PartialAdvances.Add(new Fa3PartialAdvance { Amount = sign * 6, Date = new DateTime(2026, 2, 1) });
        return f;
    }

    /// <summary>Random invoices of all four kinds go to FA(3) and back. Their amounts must be the same afterwards.</summary>
    [TestMethod]
    public void AmountsSurviveTheWayThereAndBack()
    {
        var random = new Random(4);
        decimal Cents(int max) => random.Next(max) / 100m;
        var types = new[] { InvoiceType.Invoice, InvoiceType.CreditNote, InvoiceType.Correction, InvoiceType.PrepaymentInvoice, InvoiceType.SelfBilledCreditNote };
        for (var i = 0; i < 2000; i++)
        {
            var d = InvoiceDescriptor.CreateInvoice("FV/" + i, new DateTime(2026, 3, 2), CurrencyCodes.PLN);
            d.Type = types[i % types.Length];
            d.SetSeller("S", "00-950", "Warszawa", "ul. Prosta 1", CountryCodes.PL, "");
            d.AddSellerTaxRegistration("PL5260250274", TaxRegistrationSchemeID.VA);
            d.SetBuyer("N", "31-147", "Kraków", "ul. Długa 7", CountryCodes.PL, "");
            d.AddInvoiceReferencedDocument("FV/0", new DateTime(2026, 1, 5));
            decimal lines = 0, tax = 0;
            foreach (var rate in new[] { 23m, 8m })
            {
                var quantity = random.Next(1, 9);
                var net = quantity * Cents(100000);
                d.AddTradeLineItem(rate.ToString(), "Towar", net / quantity, QuantityCodes.H87, billedQuantity: quantity, lineTotalAmount: net,
                    taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: rate);
                var part = decimal.Round(net * rate / 100, 2);
                d.AddApplicableTradeTax(net, rate, part, TaxTypes.VAT, TaxCategoryCodes.S);
                (lines, tax) = (lines + net, tax + part);
            }
            decimal prepaid = random.Next(2) * Cents(5000), rounding = (random.Next(3) - 1) * (0.01m + Cents(4));
            d.SetTotals(lines, 0, 0, lines, tax, lines + tax, prepaid, lines + tax - prepaid + rounding, rounding);

            var back = Fa3Converter.FromFa3(Fa3Converter.ToFa3(d, Told).Invoice).Invoice;
            var what = $"{d.Type}, prepaid {prepaid}, rounding {rounding}";
            Assert.AreEqual(rounding, back.RoundingAmount ?? 0, what);
            Assert.AreEqual(prepaid, back.TotalPrepaidAmount ?? 0, what);
            Assert.AreEqual(d.DuePayableAmount, back.DuePayableAmount, what);
            Assert.AreEqual(d.GrandTotalAmount, back.GrandTotalAmount, what);
            Assert.AreEqual(tax, back.TaxTotalAmount, what);
            Assert.AreEqual(lines, back.LineTotalAmount, what);
            CollectionAssert.AreEqual(d.Taxes.Select(t => (t.BasisAmount, t.TaxAmount, t.Percent)).ToList(), back.Taxes.Select(t => (t.BasisAmount, t.TaxAmount, t.Percent)).ToList(), what);
            CollectionAssert.AreEqual(d.TradeLineItems.Select(l => (l.BilledQuantity, l.NetUnitPrice, l.LineTotalAmount)).ToList(),
                back.TradeLineItems.Select(l => (l.BilledQuantity, l.NetUnitPrice, l.LineTotalAmount)).ToList(), what);
        }
    }

    [TestMethod]
    public void ASurchargeOnACreditNoteKeepsItsPrice()
    {
        var d = new InvoiceDescriptor { Type = InvoiceType.CreditNote };
        d.AddTradeCharge(null, CurrencyCodes.PLN, 12m, "Transport", TaxTypes.VAT, TaxCategoryCodes.S, 23m);
        var there = Fa3Converter.ToFa3(d, Told).Invoice;
        there.Total = -14.76m;
        Assert.AreEqual((-1m, 12m, -12m), (there.Lines[0].Quantity, there.Lines[0].NetPrice, there.Lines[0].NetAmount));
        var back = Fa3Converter.FromFa3(there).Invoice.TradeLineItems[0];
        Assert.AreEqual((1m, 12m, 12m), (back.BilledQuantity, back.NetUnitPrice, back.LineTotalAmount));
    }

    [TestMethod]
    [DataRow(CountryCodes.DE, "0403019261", TaxRegistrationSchemeID.FC, null)] // Its check digit happens to be right.
    [DataRow(CountryCodes.DE, "DE123456789", TaxRegistrationSchemeID.VA, null)]
    [DataRow(null, "5260250274", TaxRegistrationSchemeID.VA, null)]
    [DataRow(CountryCodes.PL, "526-025-02-74", TaxRegistrationSchemeID.FC, "5260250274")]
    [DataRow(CountryCodes.DE, "PL5260250274", TaxRegistrationSchemeID.VA, "5260250274")] // A foreign company registered in Poland.
    public void OnlyAPolishNumberIsANip(CountryCodes? country, string number, TaxRegistrationSchemeID scheme, string? nip)
    {
        var d = new InvoiceDescriptor { Seller = new Party { Name = "S", City = "X", Country = country }, SellerTaxRepresentative = new Party { Name = "R", City = "X", Country = country } };
        d.AddSellerTaxRegistration(number, scheme);
        d.AddSellerTaxRepresentativeTaxRegistration(number, scheme);
        var result = Fa3Converter.ToFa3(d, Told);
        Assert.AreEqual(nip, result.Invoice.Seller.Nip);
        Assert.AreEqual(nip, result.Invoice.AuthorisedParty!.Nip);
        foreach (var (missing, left) in new[] { ("Podmiot1/NIP", "SellerTaxRegistration"), ("PodmiotUpowazniony/NIP", "SellerTaxRepresentativeTaxRegistration") })
        {
            Assert.AreEqual(nip is null, result.Notes.Any(n => n.Kind == Fa3NoteKind.Missing && n.Field == missing));
            Assert.AreEqual(nip is null, result.Notes.Any(n => n.Kind == Fa3NoteKind.NotMapped && n.Field == left && n.Message.Contains(number)));
        }
    }

    [TestMethod]
    public void ThePolishNumberIsFoundAmongOthers()
    {
        var d = new InvoiceDescriptor { Seller = new Party { Name = "S", City = "X", Country = CountryCodes.PL } };
        d.AddSellerTaxRegistration("0403019261", TaxRegistrationSchemeID.FC);
        d.AddSellerTaxRegistration("PL5260250274", TaxRegistrationSchemeID.VA);
        Assert.AreEqual("5260250274", Fa3Converter.ToFa3(d, Told).Invoice.Seller.Nip);
    }

    /// <summary>Amounts beyond what a decimal can add up are refused with a clear message, whichever field they are in.</summary>
    [TestMethod]
    public void ExtremeAmountsAreRefusedClearly()
    {
        var refused = 0;
        foreach (var (path, _) in Fa3ModelTests.Properties(typeof(Fa3Invoice), "", root => root))
        foreach (var extreme in new[] { decimal.MaxValue, decimal.MinValue })
        {
            var invoice = Correction(-1);
            if (!SetEvery(invoice, path.Split('.'), extreme)) break;
            try { Fa3Converter.FromFa3(invoice); }
            catch (ArgumentException e) when (e.ParamName == "invoice" && e.InnerException is OverflowException)
            {
                StringAssert.Contains(e.Message, "too large");
                refused++;
            }
        }
        Assert.IsGreaterThan(5, refused);

        var d = new InvoiceDescriptor();
        d.AddApplicableTradeTax(decimal.MaxValue, 23, decimal.MaxValue, TaxTypes.VAT, TaxCategoryCodes.S);
        d.AddApplicableTradeTax(decimal.MaxValue, 23, decimal.MaxValue, TaxTypes.VAT, TaxCategoryCodes.S);
        Assert.AreEqual("invoice", Assert.ThrowsExactly<ArgumentException>(() => Fa3Converter.ToFa3(d, Told)).ParamName);
    }

    // Puts the value into all objects the path reaches. False when it is not an amount.
    private static bool SetEvery(object owner, string[] path, decimal value)
    {
        var property = owner.GetType().GetProperty(path[0])!;
        if (path.Length == 1)
        {
            if (property.PropertyType != typeof(decimal?)) return false;
            property.SetValue(owner, value);
            return true;
        }
        var next = property.GetValue(owner);
        if (next is IList list) return list.Count > 0 && list.Cast<object>().ToList().TrueForAll(o => SetEvery(o, path.Skip(1).ToArray(), value));
        return next is not null && SetEvery(next, path.Skip(1).ToArray(), value);
    }

    /// <summary>EN 16931 has no type for these kinds, so they do not come back. A note must say so.</summary>
    [TestMethod]
    [DataRow(Fa3Kind.KOR_ZAL, -123, InvoiceType.CreditNote, Fa3Kind.KOR)]
    [DataRow(Fa3Kind.KOR_ROZ, -123, InvoiceType.CreditNote, Fa3Kind.KOR)]
    [DataRow(Fa3Kind.KOR_ZAL, 123, InvoiceType.Correction, Fa3Kind.KOR)]
    [DataRow(Fa3Kind.KOR_ROZ, 123, InvoiceType.Correction, Fa3Kind.KOR)]
    [DataRow(Fa3Kind.UPR, 123, InvoiceType.Invoice, Fa3Kind.VAT)]
    [DataRow(Fa3Kind.ROZ, 123, InvoiceType.Invoice, Fa3Kind.VAT)]
    public void AKindThatDoesNotComeBackIsNamed(Fa3Kind kind, int total, InvoiceType type, Fa3Kind after)
    {
        var f = Fa3Samples.Simple();
        (f.Kind, f.Total) = (kind, total);
        var there = Fa3Converter.FromFa3(f);
        Assert.AreEqual(type, there.Invoice.Type);
        Assert.IsTrue(there.Notes.Any(n => n.Field == "RodzajFaktury" && n.Message.Contains($"no type for {kind}.") && n.Message.Contains($"{type}, and converted back to FA(3) it is {after}")),
            string.Join("\n", there.Notes));
        Assert.AreEqual(after, Fa3Converter.ToFa3(there.Invoice, Told).Invoice.Kind);
    }

    [TestMethod]
    public void AFinalInvoiceComesBackWhenItNamesItsAdvanceInvoice()
    {
        var f = Fa3Samples.Simple();
        f.Kind = Fa3Kind.ROZ;
        f.AdvanceInvoices.Add(new Fa3InvoiceNumber { Number = "ZAL/1" });
        var there = Fa3Converter.FromFa3(f);
        Assert.IsTrue(there.Notes.Any(n => n.Message.Contains("converted back to FA(3) it is ROZ")), string.Join("\n", there.Notes));
        Assert.AreEqual(Fa3Kind.ROZ, Fa3Converter.ToFa3(there.Invoice, Told).Invoice.Kind);
    }

    private static string Outcome(Fa3Invoice f)
    {
        var r = Fa3Converter.FromFa3(f);
        return Dump(r.Invoice) + "\n" + string.Join("\n", r.Notes);
    }

    // One line for each value, with its path.
    private static string Dump(object value)
    {
        var lines = new List<string>();
        void Add(string path, object? v, int depth)
        {
            if (v is null || depth > 8) return;
            var type = v.GetType();
            if (type.IsPrimitive || type.IsEnum || v is string or DateTime) lines.Add(FormattableString.Invariant($"{path} = {v}"));
            else if (v is decimal m) lines.Add(FormattableString.Invariant($"{path} = {m:0.############}"));
            else if (v is IEnumerable list)
            {
                var i = 0;
                foreach (var item in list) Add(path + "[" + i++ + "]", item, depth + 1);
            }
            else
                foreach (var p in type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Where(p => p.GetIndexParameters().Length == 0 && p.CanRead))
                    Add(path + "." + p.Name, p.GetValue(v), depth + 1);
        }
        Add("", value, 0);
        return string.Join("\n", lines);
    }
}
