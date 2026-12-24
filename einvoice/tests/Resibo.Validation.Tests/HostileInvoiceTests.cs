using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Resibo.Rules;

namespace Resibo.Validation.Tests;

/// <summary>Invoices come from strangers: nothing may crash, hang, read other files or use the network.</summary>
[TestClass]
public class HostileInvoiceTests
{
    private static readonly InvoiceChecker Checker = new(GermanRules.Current);
    private static readonly string Ubl = TestFiles.Text("ubl.xml");

    private static CheckResult Check(string xml, int seconds = 30)
    {
        CheckResult? result = null;
        var watch = Stopwatch.StartNew();
        // The stack of a web server thread is small.
        var thread = new Thread(() => result = Checker.Check(xml), 512 * 1024);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(seconds)), "too slow");
        Assert.IsTrue(watch.Elapsed.TotalSeconds < seconds);
        return result!;
    }

    private static string Repeat(string s, int n) => new StringBuilder().Insert(0, s, n).ToString();

    [TestMethod]
    [DataRow("<!DOCTYPE Invoice [<!ENTITY x SYSTEM \"file:///etc/passwd\">]>")]
    [DataRow("<!DOCTYPE Invoice SYSTEM \"http://127.0.0.1:9/evil.dtd\">")]
    [DataRow("<!DOCTYPE Invoice [<!ENTITY % p SYSTEM \"http://127.0.0.1:9/p\"> %p;]>")]
    [DataRow("<!DOCTYPE Invoice [<!ENTITY a \"aaaaaaaaaa\"><!ENTITY b \"&a;&a;&a;&a;&a;&a;&a;&a;\"><!ENTITY c \"&b;&b;&b;&b;&b;&b;\">]>")]
    [DataRow("<!DOCTYPE Invoice>")]
    public void DocumentTypesAreRefused(string doctype)
    {
        var result = Check(Ubl.Replace("?>\n", "?>\n" + doctype));
        Assert.IsFalse(result.IsValid);
        Assert.IsNotNull(result.Error);
        Assert.IsFalse(result.Findings.Any(f => f.Message.Contains("root:")));
    }

    [TestMethod]
    public void SchemaLocationsAreNotFollowed()
    {
        var result = Check(Ubl.Replace("<Invoice ", "<Invoice xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:schemaLocation=\"urn:x http://127.0.0.1:9/x.xsd\" "));
        Assert.IsTrue(result.IsValid, string.Join("\n", result.Findings));
    }

    [TestMethod]
    [DataRow(1_000)]
    [DataRow(1_000_000)]
    public void DeepNesting(int depth) => Assert.IsFalse(Check(Repeat("<a>", depth) + Repeat("</a>", depth)).IsValid);

    [TestMethod]
    public void DeepNestingInsideAnInvoice()
    {
        var deep = Repeat("<cac:SubInvoiceLine>", 100_000) + Repeat("</cac:SubInvoiceLine>", 100_000);
        Assert.IsFalse(Check(Ubl.Replace("<cac:InvoiceLine>", "<cac:InvoiceLine>" + deep)).IsValid);
    }

    [TestMethod]
    public void GiantNumbers()
    {
        foreach (var number in new[] { new string('9', 200_000), "0." + new string('1', 200_000), "-" + new string('0', 200_000) + "1", "1E99999999", "NaN", "INF" })
        {
            var at = Ubl.IndexOf("<cbc:PayableAmount", StringComparison.Ordinal);
            var from = Ubl.IndexOf('>', at) + 1;
            Assert.IsFalse(Check(Ubl[..from] + number + Ubl[Ubl.IndexOf('<', from)..]).IsValid, number[..Math.Min(10, number.Length)]);
        }
    }

    [TestMethod]
    public void ManyLinesAreCheckedInReasonableTime()
    {
        var from = Ubl.IndexOf("<cac:InvoiceLine>", StringComparison.Ordinal);
        var line = Ubl[from..(Ubl.IndexOf("</cac:InvoiceLine>", from, StringComparison.Ordinal) + "</cac:InvoiceLine>".Length)];
        Assert.IsFalse(Check(Ubl.Insert(from, Repeat(line, 5_000)), 60).IsValid);
    }

    [TestMethod]
    public void ManyAttributesAndLongNames()
    {
        var attributes = string.Concat(Enumerable.Range(0, 20_000).Select(i => $" a{i}=\"\""));
        Assert.IsFalse(Check(Ubl.Replace("<cbc:ID>", $"<cbc:ID{attributes}>")).IsValid);
        Assert.IsFalse(Check("<" + new string('n', 1_000_000) + "/>").IsValid);
    }
}

[TestClass]
public class PdfTests
{
    [TestMethod]
    [DataRow("plain")]
    [DataRow("RC4-40")]
    [DataRow("RC4-128")]
    [DataRow("AES-128")]
    [DataRow("AES-256-R5")]
    [DataRow("AES-256")]
    [DataRow("xref-stream-predictor")]
    [DataRow("broken-startxref")]
    public void FindsTheInvoice(string name)
    {
        var invoice = EmbeddedInvoice.Extract(File.ReadAllBytes(TestFiles.PathOf($"pdf/{name}.pdf")));
        Assert.AreEqual("factur-x.xml", invoice.FileName);
        CollectionAssert.AreEqual(File.ReadAllBytes(TestFiles.PathOf("pdf/embedded.xml")), invoice.Xml);
    }

    [TestMethod]
    public void APasswordIsNamedAsTheReason()
    {
        var e = Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(File.ReadAllBytes(TestFiles.PathOf("pdf/AES-256-password.pdf"))));
        StringAssert.Contains(e.Message, "password");
    }

    [TestMethod]
    public void ACompressionBombIsStopped()
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.SmallestSize, true))
            for (var i = 0; i < 1100; i++) z.Write(new byte[1024 * 1024]);
        var watch = Stopwatch.StartNew();
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(Pdf("/FlateDecode", packed.ToArray())));
        Assert.IsTrue(watch.Elapsed.TotalSeconds < 30);
    }

    [TestMethod]
    public void NestedFiltersAreStopped()
    {
        var data = new byte[1000];
        for (var i = 0; i < 40; i++) data = Deflate(data);
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(Pdf("[" + string.Concat(Enumerable.Repeat("/FlateDecode ", 5_000)) + "]", data)));
    }

    [TestMethod]
    public void ObjectsThatPointToThemselves()
    {
        const string loop = "%PDF-1.7\n1 0 obj 1 0 R endobj\n2 0 obj <</Type/Catalog/Names 3 0 R/AF 2 0 R>> endobj\n3 0 obj <</EmbeddedFiles 4 0 R>> endobj\n"
            + "4 0 obj <</Kids[4 0 R 4 0 R 4 0 R]>> endobj\ntrailer <</Root 2 0 R/Prev 0>>\nstartxref\n0\n%%EOF";
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(Encoding.Latin1.GetBytes(loop)));
        var deep = "%PDF-1.7\n1 0 obj " + new string('[', 1_000_000) + " endobj trailer <</Root 1 0 R>>";
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(Encoding.Latin1.GetBytes(deep)));
    }

    [TestMethod]
    public void DamagedFilesOnlyRaiseTheDocumentedException()
    {
        // RESIBO_FUZZ asks for more rounds than the usual 400 per file.
        var rounds = int.TryParse(Environment.GetEnvironmentVariable("RESIBO_FUZZ"), out var r) ? r : 400;
        var random = new Random(rounds);
        var watch = Stopwatch.StartNew();
        foreach (var file in Directory.GetFiles(TestFiles.PathOf("pdf"), "*.pdf"))
        {
            var original = File.ReadAllBytes(file);
            for (var i = 0; i < rounds; i++)
            {
                var bytes = (byte[])original.Clone();
                for (var n = random.Next(1, 12); n > 0; n--)
                    bytes[random.Next(bytes.Length)] = random.Next(3) == 0 ? (byte)"0123456789<>[]()/ R"[random.Next(19)] : (byte)random.Next(256);
                if (random.Next(4) == 0) bytes = bytes[..random.Next(bytes.Length)];
                try { EmbeddedInvoice.Extract(bytes); }
                catch (InvalidDataException) { }
                catch (Exception e) { Assert.Fail(Path.GetFileName(file) + " round " + i + ": " + e); }
            }
        }
        Assert.IsTrue(watch.Elapsed.TotalSeconds < 0.3 * rounds, watch.Elapsed.ToString());
    }

    private static byte[] Deflate(byte[] data)
    {
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) z.Write(data);
        return packed.ToArray();
    }

    private static byte[] Pdf(string filter, byte[] stream)
    {
        using var pdf = new MemoryStream();
        void Write(string s) => pdf.Write(Encoding.Latin1.GetBytes(s));
        Write("%PDF-1.7\n1 0 obj <</Type/Catalog/AF[2 0 R]>> endobj\n2 0 obj <</Type/Filespec/F(factur-x.xml)/EF<</F 3 0 R>>>> endobj\n");
        Write($"3 0 obj <</Type/EmbeddedFile/Filter {filter}/Length {stream.Length}>>\nstream\n");
        pdf.Write(stream);
        Write("\nendstream endobj\ntrailer <</Root 1 0 R>>\n%%EOF");
        return pdf.ToArray();
    }
}
