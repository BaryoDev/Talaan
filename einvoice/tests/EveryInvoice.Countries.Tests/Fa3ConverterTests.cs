using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Ksef;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;

namespace EveryInvoice.Countries.Tests;

[TestClass]
public class Fa3ConverterTests
{
    private static readonly InvoiceChecker Checker = new(PolishRules.Fa3);
    private static readonly Fa3Options Told = new()
    {
        CashMethod = false, SplitPayment = false, BuyerIsLocalAuthorityUnit = false, BuyerIsVatGroupMember = false,
        CreatedAt = new DateTimeOffset(2026, 3, 2, 9, 0, 0, TimeSpan.Zero),
    };

    private static InvoiceDescriptor Invoice()
    {
        var d = InvoiceDescriptor.CreateInvoice("FV/7", new DateTime(2026, 3, 2), CurrencyCodes.PLN);
        d.SetSeller("Sprzedawca sp. z o.o.", "00-950", "Warszawa", "ul. Prosta 1", CountryCodes.PL, "");
        d.AddSellerTaxRegistration("PL5260250274", TaxRegistrationSchemeID.VA);
        d.SetBuyer("Nabywca S.A.", "31-147", "Kraków", "ul. Długa 7", CountryCodes.PL, "K-17");
        d.AddBuyerTaxRegistration("PL1111111111", TaxRegistrationSchemeID.VA);
        d.ActualDeliveryDate = new DateTime(2026, 3, 1);
        d.AddTradeLineItem("1", "Krzesło", 50m, QuantityCodes.H87, billedQuantity: 2, lineTotalAmount: 100m,
            taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 23);
        d.AddApplicableTradeTax(100m, 23, 23m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(100m, 0m, 0m, 100m, 23m, 123m, 0m, 123m);
        return d;
    }

    private static ToFa3Result Convert(InvoiceDescriptor d, Fa3Options? options = null)
    {
        var result = Fa3Converter.ToFa3(d, options ?? Told);
        var check = Checker.Check(new MemoryStream(result.Invoice.Bytes()));
        Assert.IsTrue(check.IsValid, string.Join("\n", check.Findings) + "\n" + string.Join("\n", result.Notes));
        return result;
    }

    [TestMethod]
    public void AnOrdinaryInvoiceGoesOverWithoutNotes()
    {
        var result = Convert(Invoice());
        Assert.IsEmpty(result.Notes, string.Join("\n", result.Notes));
        Assert.IsTrue(result.IsComplete);
        var f = result.Invoice;
        Assert.AreEqual("5260250274", f.Seller.Nip);
        Assert.AreEqual("00-950 Warszawa", f.Seller.Address!.Line2);
        Assert.AreEqual("K-17", f.Buyer.CustomerNumber);
        Assert.AreEqual(123m, f.Total);
        Assert.AreEqual("szt.", f.Lines[0].Unit);
        Assert.AreEqual("23", f.Lines[0].VatRate);
        Assert.AreEqual(Fa3VatGroup.Standard, f.VatTotals.Single().Group);
    }

    [TestMethod]
    public void AssumptionsAreNamed()
    {
        var notes = Fa3Converter.ToFa3(Invoice()).Notes;
        CollectionAssert.AreEquivalent(new[] { "JST", "GV", "P_16", "P_18A" }, notes.Select(n => n.Field).ToArray());
        Assert.IsTrue(notes.All(n => n.Kind == Fa3NoteKind.Assumed));
    }

    [TestMethod]
    public void ThereAndBack()
    {
        var back = Fa3Converter.FromFa3(Convert(Invoice()).Invoice);
        Assert.IsTrue(back.IsComplete, string.Join("\n", back.Notes));
        var d = back.Invoice;
        Assert.AreEqual("FV/7", d.InvoiceNo);
        Assert.AreEqual("Kraków", d.Buyer.City);
        Assert.AreEqual("31-147", d.Buyer.Postcode);
        Assert.AreEqual("K-17", d.Buyer.ID.ID);
        Assert.AreEqual(123m, d.DuePayableAmount);
        Assert.AreEqual(50m, d.TradeLineItems[0].NetUnitPrice);
        Assert.AreEqual(QuantityCodes.H87, d.TradeLineItems[0].UnitCode);
        Assert.IsEmpty(Convert(d).Notes);
        using var stream = new MemoryStream();
        d.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);
        Assert.IsGreaterThan(0, stream.Length);
    }

    [TestMethod]
    [DataRow(TaxCategoryCodes.S, 8, "PL", Fa3VatGroup.Reduced, "8")]
    [DataRow(TaxCategoryCodes.S, 5, "PL", Fa3VatGroup.SuperReduced, "5")]
    [DataRow(TaxCategoryCodes.S, 19, "DE", Fa3VatGroup.OneStopShop, null)]
    [DataRow(TaxCategoryCodes.Z, 0, "PL", Fa3VatGroup.ZeroDomestic, "0 KR")]
    [DataRow(TaxCategoryCodes.K, 0, "DE", Fa3VatGroup.ZeroIntraCommunity, "0 WDT")]
    [DataRow(TaxCategoryCodes.G, 0, "US", Fa3VatGroup.ZeroExport, "0 EX")]
    [DataRow(TaxCategoryCodes.E, 0, "PL", Fa3VatGroup.Exempt, "zw")]
    [DataRow(TaxCategoryCodes.AE, 0, "PL", Fa3VatGroup.ReverseCharge, "oo")]
    [DataRow(TaxCategoryCodes.AE, 0, "DE", Fa3VatGroup.EuServices, "np II")]
    [DataRow(TaxCategoryCodes.AE, 0, "US", Fa3VatGroup.OutsidePoland, "np I")]
    [DataRow(TaxCategoryCodes.O, 0, "US", Fa3VatGroup.OutsidePoland, "np I")]
    public void VatRates(TaxCategoryCodes category, int percent, string country, Fa3VatGroup group, string? rate)
    {
        var d = Invoice();
        d.Taxes.Clear();
        d.TradeLineItems.Clear();
        d.Buyer.Country = Enum.Parse<CountryCodes>(country);
        d.BuyerTaxRegistration.Clear();
        d.AddBuyerTaxRegistration(country switch { "PL" => "PL1111111111", "DE" => "DE123456789", _ => "12-3456789" }, TaxRegistrationSchemeID.VA);
        d.AddTradeLineItem("1", "Towar", 100m, QuantityCodes.H87, billedQuantity: 1, lineTotalAmount: 100m, taxType: TaxTypes.VAT, categoryCode: category, taxPercent: percent);
        d.AddApplicableTradeTax(100m, percent, percent, TaxTypes.VAT, category, exemptionReason: category == TaxCategoryCodes.E ? "art. 43 ust. 1 pkt 29 ustawy" : null);
        d.SetTotals(100m, 0m, 0m, 100m, percent, 100m + percent, 0m, 100m + percent);
        var f = Convert(d).Invoice;
        Assert.AreEqual(group, f.VatTotals.Single().Group);
        Assert.AreEqual(rate, f.Lines[0].VatRate);
        if (rate is null) Assert.AreEqual((decimal)percent, f.Lines[0].OneStopShopRate);

        var back = Fa3Converter.FromFa3(f).Invoice.Taxes.Single();
        Assert.AreEqual((decimal)percent, back.Percent);
        if (!(category == TaxCategoryCodes.AE && country == "US")) Assert.AreEqual(category, back.CategoryCode);
    }

    [TestMethod]
    public void CreditNoteChangesSigns()
    {
        var d = Invoice();
        d.Type = InvoiceType.CreditNote;
        d.AddInvoiceReferencedDocument("FV/1", new DateTime(2026, 1, 5));
        var options = new Fa3Options { CashMethod = false, SplitPayment = false, BuyerIsLocalAuthorityUnit = false, BuyerIsVatGroupMember = false };
        options.KsefNumbers["FV/1"] = "5260250274-20260105-8BEF280C8D35-4D";
        var result = Convert(d, options);
        Assert.AreEqual(Fa3Kind.KOR, result.Invoice.Kind);
        Assert.AreEqual(-123m, result.Invoice.Total);
        Assert.AreEqual(-2m, result.Invoice.Lines[0].Quantity);
        Assert.AreEqual("5260250274-20260105-8BEF280C8D35-4D", result.Invoice.Correction!.Invoices[0].KsefNumber);
        var back = Fa3Converter.FromFa3(result.Invoice).Invoice;
        Assert.AreEqual(InvoiceType.CreditNote, back.Type);
        Assert.AreEqual(123m, back.GrandTotalAmount);
        Assert.AreEqual(2m, back.TradeLineItems[0].BilledQuantity);
    }

    [TestMethod]
    public void WhatIsMissingIsNamed()
    {
        var result = Fa3Converter.ToFa3(new InvoiceDescriptor(), Told);
        var missing = result.Notes.Where(n => n.Kind == Fa3NoteKind.Missing).Select(n => n.Field).ToList();
        foreach (var field in new[] { "P_1", "P_2", "P_15", "Podmiot1/NIP", "Podmiot1/Nazwa", "Podmiot1/Adres", "FaWiersz" })
            CollectionAssert.Contains(missing, field);
        Assert.IsFalse(result.IsComplete);
    }

    /// <summary>
    /// Sets every property of the invoice model, one at a time. Each one must show up in the FA(3)
    /// file or in the notes. This is the proof that nothing is dropped in silence.
    /// </summary>
    [TestMethod]
    public void NoPropertyIsDroppedInSilence()
    {
        var silent = new List<string>();
        var count = 0;
        foreach (var (path, set) in Settable(typeof(InvoiceDescriptor), "", d => d, 0))
        {
            var changed = Invoice();
            changed.AddTradeLineItem("2", "Stół", 0m, QuantityCodes.H87, billedQuantity: 1, lineTotalAmount: 0m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 23);
            string before;
            try { before = Outcome(changed); set(changed); }
            catch (TargetInvocationException) { continue; } // The model itself refuses the value.
            count++;
            if (Outcome(changed) == before) silent.Add(path);
        }
        Console.WriteLine(count + " properties");
        Assert.IsGreaterThan(200, count);
        var unexpected = silent.Except(Irrelevant).ToList();
        Assert.IsEmpty(unexpected, unexpected.Count + " of " + count + "\n" + string.Join("\n", unexpected));
    }

    // The profile belongs to the source file. The others only qualify a value that is missing here;
    // with the value they appear in the note about it.
    private static readonly string[] Irrelevant =
    {
        "Profile", "BuyerElectronicAddress.ElectronicAddressSchemeID", "SellerElectronicAddress.ElectronicAddressSchemeID",
        "BuyerTaxRegistration.SchemeID", "SellerTaxRegistration.SchemeID", "SellerTaxRepresentativeTaxRegistration.SchemeID",
        "Buyer.GlobalID.SchemeID", "Seller.GlobalID.SchemeID", "TradeLineItems.GlobalID.SchemeID", "TradeLineItems.SpecifiedTradeAllowanceCharges.Currency",
    };

    private static string Outcome(InvoiceDescriptor d)
    {
        var r = Fa3Converter.ToFa3(d, Told);
        return r.Invoice.Text() + string.Join("\n", r.Notes);
    }

    private static IEnumerable<(string, Action<InvoiceDescriptor>)> Settable(Type type, string prefix, Func<object, object> get, int depth)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        if (depth > 5) yield break;
        foreach (var p in type.GetProperties(all).Where(p => p.GetIndexParameters().Length == 0))
        {
            var kind = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            var path = prefix + p.Name;
            if (kind.IsGenericType && typeof(System.Collections.IList).IsAssignableFrom(kind))
            {
                var itemType = kind.GetGenericArguments()[0];
                object Item(object d)
                {
                    var owner = get(d);
                    var list = (System.Collections.IList?)p.GetValue(owner);
                    if (list is null) p.SetValue(owner, list = (System.Collections.IList)Activator.CreateInstance(kind)!);
                    if (list.Count == 0) list.Add(Make(itemType));
                    return list[list.Count - 1]!;
                }
                if (itemType.IsClass && itemType != typeof(string))
                    foreach (var inner in Settable(itemType, path + ".", Item, depth + 1)) yield return inner;
            }
            else if (kind.IsClass && kind != typeof(string) && kind != typeof(byte[]) && kind.Assembly == typeof(InvoiceDescriptor).Assembly)
            {
                object Child(object d)
                {
                    var owner = get(d);
                    if (p.GetValue(owner) is { } there) return there;
                    var made = Make(kind);
                    p.SetValue(owner, made);
                    return made;
                }
                if (p.CanWrite) foreach (var inner in Settable(kind, path + ".", Child, depth + 1)) yield return inner;
            }
            else if (p.CanWrite && Value(kind) is { } value) yield return (path, d => p.SetValue(get(d), value));
        }
    }

    private static object Make(Type type)
    {
        type = type.IsAbstract ? typeof(TradeAllowance) : type;
        if (type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) is { } simple) return simple.Invoke(null);
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(c => c.GetParameters().Length).First();
        return constructor.Invoke(constructor.GetParameters().Select(a => a.ParameterType == typeof(string) ? "x"
            : a.ParameterType.IsValueType ? Activator.CreateInstance(a.ParameterType) : null).ToArray());
    }

    private static object? Value(Type type) => type == typeof(string) ? "wartość"
        : type == typeof(decimal) ? 77.5m : type == typeof(int) ? 9 : type == typeof(bool) ? true
        : type == typeof(DateTime) ? new DateTime(2026, 2, 3) : type == typeof(byte[]) ? new byte[] { 1, 2 }
        : type.IsEnum ? Enum.GetValues(type).GetValue(Math.Min(5, Enum.GetValues(type).Length - 1)) : null;

    /// <summary>Every open CII and UBL sample of the lab: the result must fit the schema unless a note says what is missing.</summary>
    [TestMethod]
    [TestCategory("Lab")]
    public void LabInvoicesGiveValidFilesOrSayWhatIsMissing()
    {
        int read = 0, valid = 0, withNip = 0;
        var problems = new List<string>();
        foreach (var file in Lab.XmlFiles("open").Where(f => !f.Contains("/pl/")))
        {
            InvoiceDescriptor d;
            try { using var s = File.OpenRead(file); d = InvoiceDescriptor.Load(s); }
            catch (Exception) { continue; }
            read++;
            var r = Fa3Converter.ToFa3(d, Told);
            var check = Checker.Check(new MemoryStream(r.Invoice.Bytes()));
            if (check.IsValid) valid++;
            else if (r.Notes.All(n => n.Kind != Fa3NoteKind.Missing)) problems.Add(Path.GetFileName(file) + ": " + check.Findings.FirstOrDefault(f => f.IsBlocking));
            // With the parts only a Polish seller has, the rest must fit.
            r.Invoice.Seller.Nip = "5260250274";
            r.Invoice.Seller.Name ??= "x";
            r.Invoice.Seller.Address ??= new Fa3Address { Country = "PL", Line1 = "x" };
            check = Checker.Check(new MemoryStream(r.Invoice.Bytes()));
            if (check.IsValid) withNip++;
            else if (r.Notes.All(n => n.Kind != Fa3NoteKind.Missing || n.Field.StartsWith("Podmiot1") || n.Field.StartsWith("P_14")))
                problems.Add(Path.GetFileName(file) + " with NIP: " + check.Findings.FirstOrDefault(f => f.IsBlocking));
        }
        Console.WriteLine($"{read} read, {valid} valid, {withNip} valid with a Polish seller, the rest say what is missing, {problems.Count} problems");
        Assert.IsEmpty(problems, string.Join("\n", problems.Take(40)));
    }

    /// <summary>The official FA(3) samples become invoices that this library can save.</summary>
    [TestMethod]
    [TestCategory("Lab")]
    public void OfficialFa3SamplesBecomeInvoices()
    {
        foreach (var file in Lab.XmlFiles("open/pl/fa3"))
        {
            using var s = File.OpenRead(file);
            var r = Fa3Converter.FromFa3(Fa3Invoice.Load(s));
            Console.WriteLine($"{Path.GetFileName(file)}: {r.Invoice.Type}, {r.Notes.Count(n => n.Kind == Fa3NoteKind.NotMapped)} not mapped, {r.Notes.Count(n => n.Kind == Fa3NoteKind.Missing)} missing");
            using var target = new MemoryStream();
            r.Invoice.Save(target, ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII);
            target.Position = 0;
            Assert.AreEqual(r.Invoice.InvoiceNo, InvoiceDescriptor.Load(target).InvoiceNo);
        }
    }
}
