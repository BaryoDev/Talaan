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
