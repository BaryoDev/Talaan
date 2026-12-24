using System.Text;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace s2industries.ZUGFeRD.Test;

/// <summary>Invoices come from strangers: no DTDs, no files or network, no endless nesting.</summary>
[TestClass]
public class HostileInputTests
{
    private const string BillionLaughs = """
        <!DOCTYPE x [
          <!ENTITY a "1234567890">
          <!ENTITY b "&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;">
          <!ENTITY c "&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;">
        ]>
        """;

    private const string ExternalEntity = """<!DOCTYPE x [ <!ENTITY c SYSTEM "file:///etc/passwd"> ]>""";
    private const string ExternalDtd = """<!DOCTYPE x SYSTEM "http://localhost:1/x.dtd">""";

    public static IEnumerable<object[]> Targets()
    {
        yield return new object[] { ZUGFeRDVersion.Version1, Profile.Comfort, ZUGFeRDFormats.CII };
        yield return new object[] { ZUGFeRDVersion.Version20, Profile.Comfort, ZUGFeRDFormats.CII };
        yield return new object[] { ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII };
        yield return new object[] { ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL };
    }

    private static string Invoice(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        MemoryStream stream = new MemoryStream();
        Compat.New.Scenarios.All().First(s => s.Key == "standard").Value().Save(stream, version, profile, format);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
    }

    private static InvoiceDescriptor Load(string xml)
    {
        return InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
    }

    [TestMethod]
    [DynamicData(nameof(Targets))]
    public void DocumentTypesAreRejected(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        string xml = Invoice(version, profile, format);
        Assert.AreEqual("R-2026-001", Load(xml).InvoiceNo);

        foreach (string type in new[] { BillionLaughs, ExternalEntity, ExternalDtd })
        {
            int root = xml.IndexOf("?>", StringComparison.Ordinal) + 2;
            string hostile = xml.Insert(root, type);
            Assert.ThrowsExactly<XmlException>(() => Load(hostile), "document type only");
            if (type != ExternalDtd)
            {
                Assert.ThrowsExactly<XmlException>(() => Load(hostile.Replace("R-2026-001", "&c;")), "entity in the invoice number");
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(Targets))]
    public void DeepNestingIsRejected(ZUGFeRDVersion version, Profile profile, ZUGFeRDFormats format)
    {
        string xml = Invoice(version, profile, format);
        int end = xml.LastIndexOf("</", StringComparison.Ordinal);
        string deep = string.Concat(Enumerable.Repeat("<a>", 200_000)) + string.Concat(Enumerable.Repeat("</a>", 200_000));
        Assert.ThrowsExactly<XmlException>(() => Load(xml.Insert(end, deep)));
    }

    [TestMethod]
    public void DeepSubLinesAreRejected()
    {
        string xml = Invoice(ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        int end = xml.IndexOf("</cac:InvoiceLine>", StringComparison.Ordinal);
        string deep = string.Concat(Enumerable.Repeat("<cac:SubInvoiceLine>", 100_000)) + string.Concat(Enumerable.Repeat("</cac:SubInvoiceLine>", 100_000));
        Assert.ThrowsExactly<XmlException>(() => Load(xml.Insert(end, deep)));
    }

    [TestMethod]
    public void LinesThatContainThemselvesDoNotOverflowTheStack()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "sub-lines").Value();
        invoice.TradeLineItems[0].SetParentLineId("1.2.1"); // 1 -> 1.2 -> 1.2.1 -> 1
        MemoryStream stream = new MemoryStream();
        try
        {
            invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        }
        catch (UnsupportedException)
        {
            // Either answer is fine, a crash of the process is not.
        }
    }

    [TestMethod]
    public void TheCallersStreamStaysOpen()
    {
        MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(Invoice(ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII)));
        InvoiceDescriptor.Load(stream);
        Assert.IsTrue(stream.CanRead);
    }

    [TestMethod]
    public void FilesAreClosedAfterReadingAndWriting()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
            invoice.Save(path, ZUGFeRDVersion.Version23, Profile.Comfort);
            InvoiceDescriptor.GetVersion(path);
            InvoiceDescriptor.Load(path);
            using FileStream exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.IsTrue(exclusive.Length > 0);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
