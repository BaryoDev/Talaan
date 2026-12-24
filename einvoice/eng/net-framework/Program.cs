using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PdfSharp.Pdf;
using EveryInvoice.Ksef;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

/// <summary>Writes, reads and checks invoices with the packages. Ends with 1 when something is wrong.</summary>
internal static class Program
{
    private static int failures;

    private static int Main()
    {
        Console.WriteLine(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        // A comma as the decimal sign must not reach the files.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

        foreach (var format in new[] { ZUGFeRDFormats.UBL, ZUGFeRDFormats.CII })
        {
            Step($"XRechnung, {format}", () =>
            {
                var xml = Write(CreateInvoice(), Profile.XRechnung, format);
                Passes(checker.Check(new MemoryStream(xml)));
                var loaded = InvoiceDescriptor.Load(new MemoryStream(xml));
                Equal("2027-0042", loaded.InvoiceNo);
                Equal(355.81m, loaded.DuePayableAmount);
                Equal("Bohrmaschine für Größe „M“", loaded.TradeLineItems.Single().Name);
            });
            Step($"XRechnung without a buyer reference, {format}", () =>
            {
                var invoice = CreateInvoice();
                invoice.ReferenceOrderNo = null;
                var result = checker.Check(new MemoryStream(Write(invoice, Profile.XRechnung, format)));
                Equal(false, result.IsValid);
                Equal("BR-DE-15", result.Findings.Single(f => f.IsBlocking).RuleId);
            });
        }

        foreach (var profile in new[] { Profile.Minimum, Profile.BasicWL, Profile.Basic, Profile.Comfort, Profile.Extended })
            Step($"ZUGFeRD, {profile}", () => Passes(checker.Check(new MemoryStream(Write(CreateInvoice(), profile, ZUGFeRDFormats.CII)))));

        Step("Format error", () =>
        {
            var xml = System.Text.Encoding.UTF8.GetString(Write(CreateInvoice(), Profile.XRechnung, ZUGFeRDFormats.UBL));
            Equal(false, checker.Check(xml.Replace("cbc:IssueDate>", "cbc:IssuedOn>")).SchemaValid);
        });

        Step("Deep nesting is refused, not a crash", () =>
        {
            var deep = string.Concat(Enumerable.Repeat("<a>", 200_000)) + string.Concat(Enumerable.Repeat("</a>", 200_000));
            Equal(false, checker.Check(deep).IsValid);
        });

        Step("PDF", () =>
        {
            var plain = new MemoryStream();
            using (var document = new PdfDocument())
            {
                document.AddPage();
                document.Save(plain, false);
            }
            plain.Position = 0;
            var pdf = new MemoryStream();
            InvoicePdfProcessor.SaveToPdf(pdf, ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, plain, CreateInvoice());
            var bytes = pdf.ToArray();
            Passes(checker.Check(new MemoryStream(EmbeddedInvoice.Extract(bytes).Xml)));
            Equal("2027-0042", InvoicePdfProcessor.LoadFromPdf(new MemoryStream(bytes)).InvoiceNo);
        });

        Step("Polish FA(3)", () =>
        {
            var converted = Fa3Converter.ToFa3(CreateInvoice(), new Fa3Options { SystemInfo = "Check" });
            var xml = new MemoryStream();
            converted.Invoice.Save(xml);
            xml.Position = 0;
            var result = new InvoiceChecker(PolishRules.Fa3).Check(xml);
            Equal(true, result.Scenario is not null && result.RulesChecked.Count > 0);
        });

        Console.WriteLine(failures == 0 ? "OK" : $"{failures} steps failed");
        return failures == 0 ? 0 : 1;
    }

    private static void Step(string name, Action action)
    {
        try
        {
            action();
            Console.WriteLine("passed  " + name);
        }
        catch (Exception e)
        {
            failures++;
            Console.WriteLine($"FAILED  {name}\n{e}");
        }
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new InvalidOperationException($"Expected {expected}, got {actual}");
    }

    private static void Passes(CheckResult result)
    {
        if (!result.IsValid) throw new InvalidOperationException($"{result.Scenario} {result.Error}\n" + string.Join("\n", result.Findings));
    }

    private static byte[] Write(InvoiceDescriptor invoice, Profile profile, ZUGFeRDFormats format)
    {
        var xml = new MemoryStream();
        invoice.Save(xml, ZUGFeRDVersion.Version23, profile, format);
        return xml.ToArray();
    }

    /// <summary>The invoice of the guides, see samples.</summary>
    private static InvoiceDescriptor CreateInvoice()
    {
        var date = new DateTime(2027, 1, 15);
        var invoice = InvoiceDescriptor.CreateInvoice("2027-0042", date, CurrencyCodes.EUR);
        invoice.ActualDeliveryDate = date;
        invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        invoice.ReferenceOrderNo = "04011000-12345-03";
        invoice.SetSeller("Nordufer Werkzeuge GmbH", "24103", "Kiel", "Hafenstr. 7", CountryCodes.DE);
        invoice.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        invoice.SetSellerContact("Mara Voss", emailAddress: "rechnung@nordufer.example", phoneno: "+49 431 5550100");
        invoice.SetSellerElectronicAddress("rechnung@nordufer.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        invoice.SetBuyer("Stadt Birkenau am See", "12345", "Birkenau am See", "Rathausplatz 1", CountryCodes.DE);
        invoice.SetBuyerElectronicAddress("eingang@birkenau.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);
        invoice.AddTradeLineItem("Bohrmaschine für Größe „M“", netUnitPrice: 149.50m, QuantityCodes.H87,
            billedQuantity: 2, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19);
        invoice.AddApplicableTradeTax(basisAmount: 299.00m, percent: 19, taxAmount: 56.81m, TaxTypes.VAT, TaxCategoryCodes.S);
        invoice.SetTotals(lineTotalAmount: 299.00m, taxBasisAmount: 299.00m, taxTotalAmount: 56.81m,
            grandTotalAmount: 355.81m, duePayableAmount: 355.81m);
        invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        invoice.AddCreditorFinancialAccount(iban: "DE89370400440532013000", bic: null);
        invoice.AddTradePaymentTerms("Zahlbar innerhalb von 30 Tagen", dueDate: date.AddDays(30));
        return invoice;
    }
}
