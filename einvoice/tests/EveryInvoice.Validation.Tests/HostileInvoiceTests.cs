using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Rules;

namespace EveryInvoice.Validation.Tests;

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
    public void MillionsOfTinyElementsAreStoppedEarly()
    {
        // 80 MB. Kept in memory as nodes they would need several GB.
        var bytes = new byte[80_000_007];
        Encoding.ASCII.GetBytes("<a>").CopyTo(bytes, 0);
        for (var i = 3; i < bytes.Length - 4; i += 4) Encoding.ASCII.GetBytes("<a/>").CopyTo(bytes, i);
        Encoding.ASCII.GetBytes("</a>").CopyTo(bytes, bytes.Length - 4);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = Checker.Check(new MemoryStream(bytes));
        Assert.IsNotNull(result.Error);
        StringAssert.Contains(result.Findings.Single().Message, "more than 5000000");
        Assert.IsTrue(GC.GetAllocatedBytesForCurrentThread() - before < 600_000_000);
    }

    [TestMethod]
    public void BytesThatDoNotFitTheEncodingAreAResultNotAnException()
    {
        foreach (var version in new[] { "1.0", "1.1" })
            foreach (var mark in new[] { "", "\u00EF\u00BB\u00BF" })
                foreach (var declared in new[] { "", " encoding=\"UTF-8\"" })
                {
                    var bytes = Encoding.Latin1.GetBytes($"{mark}<?xml version=\"{version}\"{declared}?><Invoice>\u00E9</Invoice>");
                    var result = Checker.Check(new MemoryStream(bytes));
                    Assert.IsFalse(result.IsValid);
                    Assert.IsNotNull(result.Error);
                }
    }

    [TestMethod]
    public void NoInputMakesTheCheckerThrow()
    {
        // Random damage at the start of the file, where encoding and version are decided.
        var random = new Random(5);
        var utf8 = Encoding.UTF8.GetBytes(Ubl);
        var seeds = new[] { utf8, Encoding.Unicode.GetBytes("\uFEFF" + Ubl), Encoding.BigEndianUnicode.GetBytes(Ubl), Encoding.UTF32.GetBytes(Ubl),
            Encoding.UTF8.GetBytes(Ubl.Replace("version=\"1.0\"", "version=\"1.1\"")), Encoding.UTF8.GetBytes(Ubl.Replace("UTF-8", "IBM850")) };
        for (var i = 0; i < 1500; i++)
        {
            var bytes = (byte[])seeds[i % seeds.Length].Clone();
            for (var k = random.Next(1, 6); k > 0; k--) bytes[random.Next(random.Next(2) == 0 ? 60 : bytes.Length)] = (byte)random.Next(256);
            if (random.Next(5) == 0) bytes = bytes[..random.Next(bytes.Length)];
            Assert.IsNotNull(Checker.Check(new MemoryStream(bytes)));
        }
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

    private static void Refused(byte[] pdf, string? reason = null, int megabytes = 700)
    {
        InvalidDataException? error = null;
        var allocated = 0L;
        var watch = Stopwatch.StartNew();
        var thread = new Thread(() =>
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            try { EmbeddedInvoice.Extract(pdf); }
            catch (InvalidDataException e) { error = e; }
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }, 256 * 1024);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(20)), "too slow");
        Assert.IsNotNull(error);
        if (reason is not null) StringAssert.Contains(error.Message, reason);
        Assert.IsTrue(allocated < megabytes * 1_000_000L, $"{allocated:N0} bytes");
    }

    private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();

    private static byte[] Latin(string s) => Encoding.Latin1.GetBytes(s);

    private static byte[] Stream(int number, string dict, byte[] data) =>
        Join(Latin($"{number} 0 obj <<{dict}/Length {data.Length}>> stream\n"), data, Latin("\nendstream endobj\n"));

    [TestMethod]
    public void ObjectStreamsInsideObjectStreams()
    {
        // The cross-reference says object 1 is in stream 2, 2 is in stream 3, and so on.
        const int count = 200_000;
        using var rows = new MemoryStream();
        rows.Write(new byte[5]);
        for (var i = 1; i < count; i++) rows.Write(new byte[] { 2, (byte)((i + 1) >> 24), (byte)((i + 1) >> 16), (byte)((i + 1) >> 8), (byte)(i + 1) });
        var table = Deflate(rows.ToArray());
        Refused(Join(Latin("%PDF-1.7\n"),
            Stream(999_999, $"/Type/XRef/W[1 4 0]/Index[0 {count}]/Size {count}/Root 1 0 R/Filter/FlateDecode", table), Latin("startxref\n9\n%%EOF")));
    }

    [TestMethod]
    public void ObjectStreamsThatNeedEachOtherForTheirLength()
    {
        // The length of stream n is an object in stream n + 1.
        var pdf = new StringBuilder("%PDF-1.7\n");
        for (var i = 10; i < 20_000; i += 2)
            pdf.Append($"{i} 0 obj <</Type/ObjStm/N 1/First 5/Length {i + 3} 0 R>> stream\n{i + 1} 0 7 endstream endobj\n");
        Refused(Latin(pdf + "trailer <</Root 11 0 R>>"));
    }

    [TestMethod]
    [DataRow("(")]
    [DataRow("<")]
    [DataRow("<<")]
    [DataRow("[")]
    [DataRow("<</A(")]
    [DataRow("<</Length 1 0 R>> stream\n")]
    [DataRow("%")]
    public void ObjectsWithoutAnEnd(string start) =>
        Refused(Latin("%PDF-1.7\n" + string.Concat(Enumerable.Range(1, 20_000).Select(i => $"{i} 0 obj{start}\n")) + string.Concat(Enumerable.Repeat("trailer" + start + "\n", 20_000))));

    [TestMethod]
    public void ManyObjectsAtTheSameLargePlace()
    {
        var head = string.Concat(Enumerable.Range(10, 20_000).Select(i => $"{i} 0 "));
        var data = Deflate(Join(Latin(head + "("), Enumerable.Repeat((byte)'a', 20_000_000).ToArray()));
        Refused(Join(Latin("%PDF-1.7\n"), Stream(2, $"/Type/ObjStm/N 20000/First {head.Length}/Filter/FlateDecode", data), Latin("trailer <</Root 10 0 R>>")));
    }

    // A tagged PDF of many pages: a quarter of a million small objects, compressed or not. It is
    // honest, so it has to work, also when its cross-reference is damaged and everything is searched.
    [TestMethod]
    [DataRow(200, true)]
    [DataRow(200, false)]
    [DataRow(100_000, true)]
    [DataRow(100_000, false)]
    [DataRow(0, true)]
    [DataRow(0, false)]
    public void LargeHonestFilesAreRead(int perStream, bool withInvoice)
    {
        const int tags = 250_000;
        var xml = File.ReadAllBytes(TestFiles.PathOf("pdf/embedded.xml"));
        using var pdf = new MemoryStream();
        pdf.Write(Latin("%PDF-1.7\n"));
        pdf.Write(Stream(1, "/Type/EmbeddedFile/Filter/FlateDecode", Deflate(xml)));
        var objects = new List<(int Number, string Text)>
        {
            (2, "<</Type/Catalog/StructTreeRoot 10 0 R" + (withInvoice ? "/AF[3 0 R]" : "") + ">>"),
            (3, withInvoice ? "<</Type/Filespec/F(factur-x.xml)/EF<</F 1 0 R>>>>" : "null"),
        };
        for (var i = 10; i < 10 + tags; i++)
            objects.Add((i, $"<</Type/StructElem/S/TD/P {i / 8 + 9} 0 R/Pg 5 0 R/K[{i % 90}]/A<</O/Layout/BBox[{i % 600}.5 {i % 700} {i % 500} {i % 800}.25]/Placement/Block>>>>"));
        if (perStream == 0) foreach (var (number, text) in objects) pdf.Write(Latin($"{number} 0 obj {text} endobj\n"));
        else
        {
            var next = 1_000_000;
            foreach (var part in objects.Chunk(perStream))
            {
                var (head, body) = (new StringBuilder(), new StringBuilder());
                foreach (var (number, text) in part) { head.Append($"{number} {body.Length} "); body.Append(text).Append('\n'); }
                pdf.Write(Stream(next++, $"/Type/ObjStm/N {part.Length}/First {head.Length}/Filter/FlateDecode", Deflate(Latin(head.ToString() + body))));
            }
        }
        pdf.Write(Latin("trailer <</Root 2 0 R>>\nstartxref\n7\n%%EOF"));
        if (withInvoice) CollectionAssert.AreEqual(xml, EmbeddedInvoice.Extract(pdf.ToArray()).Xml);
        else StringAssert.Contains(Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(pdf.ToArray())).Message, "no embedded files");
    }

    [TestMethod]
    public void ADoubleCompressionBomb()
    {
        var inner = Deflate(Join(Latin("<Invoice>"), Enumerable.Repeat((byte)' ', 100_000_000).ToArray()));
        Refused(Pdf("[/FlateDecode/FlateDecode]", Deflate(inner)), "size limit", 200);
    }

    [TestMethod]
    public void TheSizeLimitCanBeChanged()
    {
        var xml = Join(Latin("<Invoice>"), Enumerable.Repeat((byte)' ', 25_000_000).ToArray(), Latin("</Invoice>"));
        var pdf = Pdf("/FlateDecode", Deflate(xml));
        Refused(pdf, "size limit");
        Assert.AreEqual(xml.Length, EmbeddedInvoice.Extract(pdf, 30_000_000).Xml.Length);
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(pdf, xml.Length - 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EmbeddedInvoice.Extract(pdf, 0));
    }

    private static byte[] WithFiles(params (string Name, string Xml, bool InNames)[] files) =>
        WithFiles(files, _ => "");

    private static byte[] WithFiles((string Name, string Xml, bool InNames)[] files, Func<int, string> relationship)
    {
        var specs = files.Select((f, i) => (f.InNames, Ref: $"{10 + 2 * i} 0 R", f.Name)).ToList();
        var pdf = "%PDF-1.7\n1 0 obj <</Type/Catalog/AF[" + string.Join(" ", specs.Where(s => !s.InNames).Select(s => s.Ref))
            + "]/Names<</EmbeddedFiles<</Names[" + string.Join(" ", specs.Where(s => s.InNames).Select(s => $"({s.Name}) {s.Ref}")) + "]>>>>>> endobj\n";
        for (var i = 0; i < files.Length; i++)
            pdf += $"{10 + 2 * i} 0 obj <</Type/Filespec{relationship(i)}/F({files[i].Name})/EF<</F {11 + 2 * i} 0 R>>>> endobj\n"
                + $"{11 + 2 * i} 0 obj <</Length {files[i].Xml.Length}>> stream\n{files[i].Xml}\nendstream endobj\n";
        return Latin(pdf + "trailer <</Root 1 0 R>>");
    }

    private const string Line = "<ram:IncludedSupplyChainTradeLineItem/>";

    // The five values that make two files the same invoice, in each format.
    private static string Zugferd1(string number = "R-1", string date = "20250131", string seller = "Muster GmbH", string currency = "EUR", string total = "119.00", string line = Line) =>
        $"<rsm:CrossIndustryDocument xmlns:rsm='urn:ferd:CrossIndustryDocument:invoice:1p0' xmlns:ram='r'><rsm:HeaderExchangedDocument><ram:ID>{number}</ram:ID>"
        + $"<ram:IssueDateTime><DateTimeString format='102'>{date}</DateTimeString></ram:IssueDateTime></rsm:HeaderExchangedDocument><rsm:SpecifiedSupplyChainTradeTransaction>{line}"
        + $"<ram:ApplicableSupplyChainTradeAgreement><ram:SellerTradeParty><ram:Name>{seller}</ram:Name></ram:SellerTradeParty></ram:ApplicableSupplyChainTradeAgreement>"
        + $"<ram:ApplicableSupplyChainTradeSettlement><ram:InvoiceCurrencyCode>{currency}</ram:InvoiceCurrencyCode><ram:SpecifiedTradeSettlementMonetarySummation>"
        + $"<ram:GrandTotalAmount>{total}</ram:GrandTotalAmount></ram:SpecifiedTradeSettlementMonetarySummation></ram:ApplicableSupplyChainTradeSettlement></rsm:SpecifiedSupplyChainTradeTransaction></rsm:CrossIndustryDocument>";

    private static string Cii(string profile, string total = "119", string more = "", string line = Line) =>
        $"<rsm:CrossIndustryInvoice xmlns:rsm='x' xmlns:ram='r'><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>{profile}</ram:ID>"
        + "</ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext><rsm:ExchangedDocument><ram:ID>R-1</ram:ID><ram:IssueDateTime><DateTimeString format='102'>20250131</DateTimeString>"
        + "</ram:IssueDateTime></rsm:ExchangedDocument><rsm:SupplyChainTradeTransaction>" + line + "<ram:ApplicableHeaderTradeAgreement><ram:SellerTradeParty><ram:Name>Muster  GmbH </ram:Name></ram:SellerTradeParty>"
        + "</ram:ApplicableHeaderTradeAgreement><ram:ApplicableHeaderTradeSettlement><ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode><ram:SpecifiedTradeSettlementHeaderMonetarySummation>"
        + $"<ram:GrandTotalAmount>{total}</ram:GrandTotalAmount>{more}</ram:SpecifiedTradeSettlementHeaderMonetarySummation></ram:ApplicableHeaderTradeSettlement></rsm:SupplyChainTradeTransaction></rsm:CrossIndustryInvoice>";

    private const string UblVersion = "<Invoice xmlns='u'><ID>R-1</ID><IssueDate>2025-01-31</IssueDate><DocumentCurrencyCode>EUR</DocumentCurrencyCode><AccountingSupplierParty><Party><PartyLegalEntity>"
        + "<RegistrationName>Muster GmbH</RegistrationName></PartyLegalEntity></Party></AccountingSupplierParty><LegalMonetaryTotal><TaxInclusiveAmount>119.0</TaxInclusiveAmount></LegalMonetaryTotal><InvoiceLine/></Invoice>";

    [TestMethod]
    public void TheNewestFormatOfOneInvoiceIsTaken()
    {
        var old = Zugferd1();
        var v20 = Cii("urn:cen.eu:en16931:2017#compliant#urn:zugferd.de:2p0:basic");
        var now = Cii("urn:cen.eu:en16931:2017");
        foreach (var files in new[]
        {
            new[] { ("ZUGFeRD-invoice.xml", old, true), ("factur-x.xml", now, true) },
            new[] { ("factur-x.xml", now, false), ("ZUGFeRD-invoice.xml", old, true) },
            // The format counts, not the name.
            new[] { ("factur-x.xml", old, true), ("zugferd.xml", now, true) },
            new[] { ("a.xml", old, true), ("b.xml", v20, true), ("c.xml", now, true), ("d.xml", old, true) },
        })
        {
            var found = EmbeddedInvoice.Extract(WithFiles(files));
            Assert.AreEqual(now, Encoding.UTF8.GetString(found.Xml));
            StringAssert.Contains(found.Note, "Used: " + found.FileName + " (CII). Not used: ");
            StringAssert.Contains(found.Note, "(ZUGFeRD 1.0)");
        }
        Assert.AreEqual(v20, Encoding.UTF8.GetString(EmbeddedInvoice.Extract(WithFiles(("a.xml", old, true), ("b.xml", v20, true))).Xml));
        Assert.IsNull(EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", now, true), ("factur-x.xml", now, false))).Note);
    }

    [TestMethod]
    public void NameAndRelationshipBreakATie()
    {
        var cii = Cii("urn:cen.eu:en16931:2017");
        string Name(params (string, string, bool)[] files) => EmbeddedInvoice.Extract(WithFiles(files)).FileName;
        Assert.AreEqual("factur-x.xml", Name(("xrechnung.xml", UblVersion, true), ("factur-x.xml", cii, true)));
        Assert.AreEqual("xrechnung.xml", Name(("zugferd.xml", cii, true), ("xrechnung.xml", UblVersion, true)));

        var two = new[] { ("a.xml", cii, true), ("b.xml", UblVersion, true) };
        Assert.AreEqual("b.xml", EmbeddedInvoice.Extract(WithFiles(two, i => i == 0 ? "/AFRelationship/Data" : "/AFRelationship/Alternative")).FileName);
        Assert.AreEqual("a.xml", EmbeddedInvoice.Extract(WithFiles(two, i => i == 0 ? "/AFRelationship/Source" : "/AFRelationship/Unspecified")).FileName);
        // Nothing puts one before the other.
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(two)));
    }

    // MINIMUM and BASIC WL hold totals only. The complete invoice counts, whatever its age or name.
    [TestMethod]
    [DataRow("urn:factur-x.eu:1p0:minimum")]
    [DataRow("urn:factur-x.eu:1p0:basicwl")]
    public void AFileWithInvoiceLinesComesFirst(string profile)
    {
        var totals = Cii(profile, line: "");
        var full = Cii("urn:cen.eu:en16931:2017");
        foreach (var files in new[]
        {
            new[] { ("factur-x.xml", totals, true), ("xrechnung.xml", UblVersion, true) },
            new[] { ("factur-x.xml", totals, true), ("zugferd.xml", full, true) },
            new[] { ("factur-x.xml", totals, true), ("ZUGFeRD-invoice.xml", Zugferd1(), true) },
            new[] { ("a.xml", totals, true), ("b.xml", Zugferd1(), true) },
        })
        foreach (var order in new[] { files, Enumerable.Reverse(files).ToArray() })
        {
            var found = EmbeddedInvoice.Extract(WithFiles(order));
            Assert.AreEqual(files[1].Item2, Encoding.UTF8.GetString(found.Xml));
            StringAssert.Contains(found.Note, "Not used: " + files[0].Item1 + " (CII, without invoice lines).");
        }

        // Then the format: the old file with lines loses to a newer one with lines.
        var three = EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", totals, true), ("zugferd-invoice.xml", Zugferd1(), true), ("zugferd.xml", full, true)));
        Assert.AreEqual("zugferd.xml", three.FileName);
        // Neither has lines: the newest format, as before.
        Assert.AreEqual("b.xml", EmbeddedInvoice.Extract(WithFiles(("a.xml", Zugferd1(line: ""), true), ("b.xml", totals, true))).FileName);
        // A line with the wrong place does not count.
        var misplaced = Cii(profile, line: "", more: Line);
        Assert.AreEqual("xrechnung.xml", EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", misplaced, true), ("xrechnung.xml", UblVersion, true))).FileName);
        // Another total is still another invoice.
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", Cii(profile, "118", line: ""), true), ("xrechnung.xml", UblVersion, true))));
    }

    [TestMethod]
    public void OneDifferentValueMakesItAnotherInvoice()
    {
        var now = Cii("urn:cen.eu:en16931:2017");
        foreach (var other in new[]
        {
            Zugferd1(number: "R-2"), Zugferd1(date: "20250130"), Zugferd1(seller: "Muster AG"), Zugferd1(currency: "CHF"), Zugferd1(total: "119.01"),
            // Not readable.
            Zugferd1(number: " "), Zugferd1(date: "31.01.2025"), Zugferd1(total: "119,00"), Zugferd1(seller: "<b>Muster GmbH</b>"),
            Zugferd1().Replace("format='102'", "format='610'"), Zugferd1().Replace("GrandTotalAmount", "Total"), Zugferd1().Replace("</rsm:CrossIndustryDocument>", ""),
            Cii("urn:zugferd.de:2p0:minimum", more: "<ram:GrandTotalAmount>119</ram:GrandTotalAmount>"),
        })
        {
            var e = Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("ZUGFeRD-invoice.xml", other, true), ("factur-x.xml", now, true))), other);
            Assert.AreEqual("The PDF holds more than one invoice: ZUGFeRD-invoice.xml, factur-x.xml.", e.Message);
        }
        // One of three is enough.
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("a.xml", now, true), ("b.xml", Zugferd1(), true), ("c.xml", Zugferd1(total: "1"), true))));
    }

    [TestMethod]
    public void SeveralDifferentInvoicesAreAnError()
    {
        const string a = "<Invoice>1</Invoice>", b = "<Invoice>2</Invoice>", other = "<Something/>";
        foreach (var names in new[] { true, false })
        {
            var e = Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", a, names), ("Factur-X.xml", b, false))));
            Assert.AreEqual("The PDF holds more than one invoice: factur-x.xml, Factur-X.xml.", e.Message);
        }
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("factur-x.xml", a, true), ("xrechnung.xml", b, true))));
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("a.xml", a, true), ("b.xml", b, true))));

        string Found(params (string, string, bool)[] files) => Encoding.Latin1.GetString(EmbeddedInvoice.Extract(WithFiles(files)).Xml);
        Assert.AreEqual(a, Found(("factur-x.xml", a, true), ("factur-x.xml", a, false)));
        Assert.AreEqual(b, Found(("a.xml", a, true), ("factur-x.xml", b, true)));
        Assert.AreEqual(b, Found(("a.xml", other, true), ("b.xml", b, true)));
        Assert.AreEqual(b, Found(("order-x.xml", "<Order/>", true), ("b.xml", b, true)));
        Assert.AreEqual("<Order/>", Found(("order-x.xml", "<Order/>", true)));
        Assert.ThrowsExactly<InvalidDataException>(() => EmbeddedInvoice.Extract(WithFiles(("a.xml", other, true))));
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
        // EVERYINVOICE_FUZZ asks for more rounds than the usual 400 per file.
        var rounds = int.TryParse(Environment.GetEnvironmentVariable("EVERYINVOICE_FUZZ"), out var r) ? r : 400;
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
