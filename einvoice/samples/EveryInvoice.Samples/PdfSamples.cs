using PdfSharp.Pdf;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

namespace EveryInvoice.Samples;

/// <summary>Invoices inside PDF files.</summary>
[TestClass]
public class PdfSamples
{
    /// <summary>One empty page stands for the invoice your own program draws.</summary>
    public static void CreatePlainPdf(string path)
    {
        using var document = new PdfDocument();
        document.AddPage();
        document.Save(path);
    }

    [TestMethod]
    public async Task WriteReadCheck()
    {
        using var folder = new WorkFolder();
        CreatePlainPdf("plain.pdf");

        #region pdf-write
        InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

        // plain.pdf is the page people read. The XML is added to it.
        await InvoicePdfProcessor.SaveToPdfAsync("invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort,
            ZUGFeRDFormats.CII, "plain.pdf", invoice);
        #endregion

        #region pdf-read
        InvoiceDescriptor loaded = await InvoicePdfProcessor.LoadFromPdfAsync("invoice.pdf");
        Console.WriteLine(loaded.InvoiceNo);
        #endregion

        Assert.AreEqual("2027-0042", loaded.InvoiceNo);

        #region pdf-check
        EmbeddedInvoice embedded = EmbeddedInvoice.Extract(File.ReadAllBytes("invoice.pdf"));
        Console.WriteLine($"Found {embedded.FileName}");

        var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);
        CheckResult result = checker.Check(new MemoryStream(embedded.Xml));
        #endregion

        Assert.AreEqual("factur-x.xml", embedded.FileName);
        Assert.IsTrue(result.IsValid, string.Join("\n", result.Findings));
    }

    [TestMethod]
    [DataRow("pdf", "")]
    [DataRow("xml", "")]
    [DataRow("empty pdf", "The PDF has no embedded files")]
    public void Incoming(string kind, string expected)
    {
        using var folder = new WorkFolder();
        CreatePlainPdf("plain.pdf");
        switch (kind)
        {
            case "xml": File.WriteAllText("incoming", InvoiceSamples.CreateXml()); break;
            case "empty pdf": File.Copy("plain.pdf", "incoming"); break;
            default:
                InvoicePdfProcessor.SaveToPdf("incoming", ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII,
                    "plain.pdf", InvoiceSamples.CreateInvoice());
                break;
        }
        var checker = new InvoiceChecker(GermanRules.Current);
        CheckResult? result = null;
        string? problem = null;

        #region incoming
        byte[] bytes = File.ReadAllBytes("incoming");
        try
        {
            if (EmbeddedInvoice.IsPdf(bytes)) bytes = EmbeddedInvoice.Extract(bytes).Xml;
            result = checker.Check(new MemoryStream(bytes));   // does not throw for a bad invoice
        }
        catch (InvalidDataException e)
        {
            problem = e.Message;   // damaged PDF, password, or no invoice inside
        }
        #endregion

        if (expected.Length == 0) Assert.IsTrue(result!.IsValid);
        else StringAssert.StartsWith(problem!, expected);
    }
}
