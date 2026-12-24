using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

namespace s2industries.ZUGFeRD.PDF.Test;

/// <summary>Where the invoice can be in a PDF, and what happens if there are two.</summary>
[TestClass]
public class AttachmentTests
{
    private static byte[] Invoice(string number)
    {
        InvoiceDescriptor invoice = InvoiceDescriptor.CreateInvoice(number, new DateTime(2026, 1, 31), CurrencyCodes.EUR);
        MemoryStream stream = new MemoryStream();
        invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended);
        return stream.ToArray();
    }

    /// <summary>A small PDF. The first attachment is object 4 (its file 5), the second one 6 and 7.</summary>
    private static MemoryStream Pdf(string catalog, params (string Specification, byte[] Content)[] attachments)
    {
        List<byte[]> objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<</Type/Catalog/Pages 2 0 R" + catalog + ">>"),
            Encoding.ASCII.GetBytes("<</Type/Pages/Kids[3 0 R]/Count 1>>"),
            Encoding.ASCII.GetBytes("<</Type/Page/Parent 2 0 R/MediaBox[0 0 100 100]>>")
        };
        foreach ((string specification, byte[] content) in attachments)
        {
            objects.Add(Encoding.ASCII.GetBytes("<</Type/Filespec" + specification.Replace("@", (objects.Count + 2) + " 0 R") + ">>"));
            objects.Add(Encoding.ASCII.GetBytes($"<</Type/EmbeddedFile/Length {content.Length}>>\nstream\n").Concat(content).Concat(Encoding.ASCII.GetBytes("\nendstream")).ToArray());
        }

        MemoryStream result = new MemoryStream();
        void Write(string text) { result.Write(Encoding.ASCII.GetBytes(text)); }
        Write("%PDF-1.7\n");
        List<long> offsets = new List<long>();
        foreach (byte[] item in objects)
        {
            offsets.Add(result.Position);
            Write($"{offsets.Count} 0 obj\n");
            result.Write(item);
            Write("\nendobj\n");
        }
        long xref = result.Position;
        Write($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n" + String.Concat(offsets.Select(o => $"{o:D10} 00000 n \n"))
            + $"trailer\n<</Size {objects.Count + 1}/Root 1 0 R>>\nstartxref\n{xref}\n%%EOF\n");
        result.Position = 0;
        return result;
    }

    private const string FACTUR_X = "/F(factur-x.xml)/UF(factur-x.xml)/EF<</F @>>";

    [TestMethod]
    [DataRow("/AF[4 0 R]", FACTUR_X)]
    [DataRow("/AF[4 0 R]", "/F(factur-x.xml)/EF<</UF @>>")]
    [DataRow("/AF[4 0 R]", "/UF(folder/Factur-X.XML)/EF<</F @>>")]
    [DataRow("/AF[4 0 R]", "/F(rechnung-4711.xml)/EF<</F @>>")]
    [DataRow("/Names<</EmbeddedFiles<</Names[(factur-x.xml) 4 0 R]>>>>", FACTUR_X)]
    [DataRow("/Names<</EmbeddedFiles<</Kids[<</Names[(factur-x.xml) 4 0 R]>>]>>>>", FACTUR_X)]
    public void TheInvoiceIsFound(string catalog, string specification)
    {
        Assert.AreEqual("A1", InvoicePdfProcessor.LoadFromPdf(Pdf(catalog, (specification, Invoice("A1")))).InvoiceNo);
    }

    [TestMethod]
    public void TwoDifferentInvoicesAreRefused()
    {
        const string catalog = "/AF[4 0 R]/Names<</EmbeddedFiles<</Names[(factur-x.xml) 6 0 R]>>>>";
        UnsupportedException exception = Assert.ThrowsException<UnsupportedException>(
            () => InvoicePdfProcessor.LoadFromPdf(Pdf(catalog, (FACTUR_X, Invoice("A1")), (FACTUR_X, Invoice("A2")))));
        Assert.AreEqual("The PDF holds more than one invoice: factur-x.xml, factur-x.xml.", exception.Message);

        // the same invoice twice is no problem
        Assert.AreEqual("A1", InvoicePdfProcessor.LoadFromPdf(Pdf(catalog, (FACTUR_X, Invoice("A1")), (FACTUR_X, Invoice("A1")))).InvoiceNo);
    }

    private static byte[] Invoice(ZUGFeRDVersion version, ZUGFeRDFormats format = ZUGFeRDFormats.CII, Action<InvoiceDescriptor>? change = null, string comment = "", Profile profile = Profile.Extended)
    {
        InvoiceDescriptor invoice = InvoiceDescriptor.CreateInvoice("A1", new DateTime(2026, 1, 31), CurrencyCodes.EUR);
        invoice.SetSeller("Muster  GmbH", "80333", "München", "Weg 1", CountryCodes.DE);
        invoice.SetBuyer("Kunde AG", "10115", "Berlin", "Weg 2", CountryCodes.DE);
        invoice.Seller.SpecifiedLegalOrganization = new LegalOrganization() { TradingBusinessName = "Muster GmbH" };
        invoice.SetTotals(100m, 0m, 0m, 100m, 19m, 119m, 0m, 119m);
        invoice.OrderNo = version + " " + format + comment; // tells which file was read
        change?.Invoke(invoice);
        MemoryStream stream = new MemoryStream();
        invoice.Save(stream, version, format == ZUGFeRDFormats.UBL ? Profile.XRechnung : profile, format);
        return stream.ToArray();
    }

    private static string Specification(string name, string? relationship = null)
    {
        return $"/F({name})/UF({name})/EF<</F @>>" + (relationship == null ? "" : "/AFRelationship/" + relationship);
    }

    private static string? Read(params (string, byte[])[] attachments)
    {
        // the order of the files must not matter
        string catalog = "/AF[" + String.Join(" ", attachments.Select((_, i) => (4 + 2 * i) + " 0 R")) + "]";
        string?[] found = new[] { attachments, Enumerable.Reverse(attachments).ToArray() }.Select(a =>
        {
            try
            {
                return InvoicePdfProcessor.LoadFromPdf(Pdf(catalog, a)).OrderNo;
            }
            catch (UnsupportedException exception)
            {
                StringAssert.StartsWith(exception.Message, "The PDF holds more than one invoice: ");
                return "refused";
            }
        }).ToArray();
        Assert.AreEqual(found[0], found[1]);
        return found[0];
    }

    /// <summary>One invoice in several formats, as some programs do for old readers. The same rule as in EveryInvoice.Validation.</summary>
    [TestMethod]
    public void TheNewestFormatOfOneInvoiceIsTaken()
    {
        (string, byte[]) v1 = (Specification("ZUGFeRD-invoice.xml", "Alternative"), Invoice(ZUGFeRDVersion.Version1));
        (string, byte[]) v20 = (Specification("zugferd-invoice.xml", "Alternative"), Invoice(ZUGFeRDVersion.Version20));
        (string, byte[]) v23 = (Specification("factur-x.xml"), Invoice(ZUGFeRDVersion.Version23));
        Assert.AreEqual("Version23 CII", Read(v1, v23));
        Assert.AreEqual("Version20 CII", Read(v1, v20));
        Assert.AreEqual("Version23 CII", Read(v1, v20, v23));
        Assert.AreEqual("Version23 CII", Read(v1, v1, v23));
        // the format is stronger than the name
        Assert.AreEqual("Version23 CII", Read((Specification("factur-x.xml", "Alternative"), v1.Item2), (Specification("zugferd.xml"), v23.Item2)));
    }

    [TestMethod]
    public void AFileWithInvoiceLinesComesFirst()
    {
        static void Line(InvoiceDescriptor invoice) => invoice.AddTradeLineItem("1", "Holz", 100m, QuantityCodes.C62, billedQuantity: 1, lineTotalAmount: 100m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        (string, byte[]) full = (Specification("xrechnung.xml", "Data"), Invoice(ZUGFeRDVersion.Version23, ZUGFeRDFormats.UBL, Line));
        (string, byte[]) old = (Specification("ZUGFeRD-invoice.xml"), Invoice(ZUGFeRDVersion.Version1, change: Line));
        (string, byte[]) oldWithout = (Specification("ZUGFeRD-invoice.xml"), Invoice(ZUGFeRDVersion.Version1));
        foreach (Profile profile in new[] { Profile.Minimum, Profile.BasicWL })
        {
            (string, byte[]) small = (Specification("factur-x.xml", "Alternative"), Invoice(ZUGFeRDVersion.Version23, change: Line, comment: " small", profile: profile));
            Assert.AreEqual("Version23 UBL", Read(small, full));
            Assert.AreEqual("Version1 CII", Read(small, old));
            Assert.AreEqual("Version23 UBL", Read(small, old, full));
            Assert.AreEqual("Version23 CII small", Read(small, oldWithout));
            Assert.AreEqual("refused", Read((small.Item1, Invoice(ZUGFeRDVersion.Version23, change: i => i.GrandTotalAmount = 120m, profile: profile)), full));
        }
    }

    [TestMethod]
    public void NameAndRelationshipBreakATie()
    {
        byte[] cii = Invoice(ZUGFeRDVersion.Version23), ubl = Invoice(ZUGFeRDVersion.Version23, ZUGFeRDFormats.UBL), other = Invoice(ZUGFeRDVersion.Version23, comment: " other");
        Assert.AreEqual("Version23 CII", Read((Specification("factur-x.xml"), cii), (Specification("xrechnung.xml", "Alternative"), ubl)));
        Assert.AreEqual("Version23 UBL", Read((Specification("zugferd.xml"), cii), (Specification("xrechnung.xml"), ubl)));
        Assert.AreEqual("Version23 CII", Read((Specification("factur-x.xml", "Alternative"), cii), (Specification("factur-x.xml", "Data"), other)));
        Assert.AreEqual("Version23 CII other", Read((Specification("factur-x.xml", "Supplement"), cii), (Specification("factur-x.xml", "Source"), other)));
        Assert.AreEqual("refused", Read((Specification("factur-x.xml", "Data"), cii), (Specification("factur-x.xml", "Data"), other)));
        // without a standard name
        Assert.AreEqual("Version23 CII", Read((Specification("old.xml"), Invoice(ZUGFeRDVersion.Version1)), (Specification("new.xml"), cii)));
    }

    [TestMethod]
    public void OneDifferentValueMakesItAnotherInvoice()
    {
        byte[] v23 = Invoice(ZUGFeRDVersion.Version23);
        foreach (Action<InvoiceDescriptor> change in new Action<InvoiceDescriptor>[]
                 {
                     i => i.InvoiceNo = "A2", i => i.InvoiceDate = new DateTime(2026, 2, 1), i => i.Seller.Name = "MUSTER GmbH", i => i.Currency = CurrencyCodes.CHF, i => i.GrandTotalAmount = 119.01m
                 })
        {
            Assert.AreEqual("refused", Read((Specification("ZUGFeRD-invoice.xml"), Invoice(ZUGFeRDVersion.Version1, change: change)), (Specification("factur-x.xml"), v23)));
        }

        // values that cannot be read, or damaged xml
        string text = Encoding.UTF8.GetString(Invoice(ZUGFeRDVersion.Version1));
        const string total = "GrandTotalAmount currencyID=\"EUR\">119.00<";
        StringAssert.Contains(text, total);
        Assert.AreEqual("Version23 CII", Read((Specification("ZUGFeRD-invoice.xml"), Encoding.UTF8.GetBytes(text.Replace(total, total.Replace("119.00", "119")))), (Specification("factur-x.xml"), v23)));
        foreach (string wrong in new[] { text.Replace(total, total.Replace("119.00", "119,00")), text.Replace(total, total.Replace("119.00", "")), text.Replace("format=\"102\"", "format=\"610\""), text[..^10] })
        {
            Assert.AreNotEqual(text, wrong);
            Assert.AreEqual("refused", Read((Specification("ZUGFeRD-invoice.xml"), Encoding.UTF8.GetBytes(wrong)), (Specification("factur-x.xml"), v23)));
        }
    }

    [TestMethod]
    public void AStandardNameWins()
    {
        InvoiceDescriptor invoice = InvoicePdfProcessor.LoadFromPdf(Pdf("/AF[4 0 R 6 0 R]", ("/F(other.xml)/EF<</F @>>", Invoice("A1")), (FACTUR_X, Invoice("A2"))));
        Assert.AreEqual("A2", invoice.InvoiceNo);
    }

    [TestMethod]
    public void OtherXmlFilesAreNoInvoices()
    {
        Assert.IsNull(InvoicePdfProcessor.LoadFromPdf(Pdf("/AF[4 0 R]", ("/F(data.xml)/EF<</F @>>", Encoding.ASCII.GetBytes("<data/>")))));
    }

    [TestMethod]
    public void AFailedSaveKeepsThePdf()
    {
        string source = Path.GetTempFileName(), target = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(source, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "dummy.pdf")));
            File.WriteAllText(target, "old");
            InvoiceDescriptor invoice = InvoiceDescriptor.CreateInvoice("A1", new DateTime(2026, 1, 31), CurrencyCodes.Unknown);
            Exception? error = null;
            try { InvoicePdfProcessor.SaveToPdf(target, ZUGFeRDVersion.Version23, Profile.Extended, ZUGFeRDFormats.CII, source, invoice); } catch (Exception ex) { error = ex; }
            Assert.IsNotNull(error);
            Assert.AreEqual("old", File.ReadAllText(target));
        }
        finally
        {
            File.Delete(source);
            File.Delete(target);
        }
    }
}
