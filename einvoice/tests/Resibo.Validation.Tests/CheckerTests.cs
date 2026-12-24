using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Resibo.Rules;

namespace Resibo.Validation.Tests;

[TestClass]
public class CheckerTests
{
    private const string XRechnung = "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0";
    private static readonly InvoiceChecker Checker = new(GermanRules.Current);
    private static readonly string Ubl = TestFiles.Text("ubl.xml");

    [TestMethod]
    public void ValidInvoicesPassAndNameTheRules()
    {
        foreach (var file in new[] { "ubl.xml", "cii.xml" })
        {
            using var stream = File.OpenRead(TestFiles.PathOf(file));
            var result = Checker.Check(stream);
            Assert.IsTrue(result.IsValid, string.Join("\n", result.Findings));
            Assert.IsTrue(result.SchemaValid);
            Assert.IsNull(result.Error);
            Assert.AreEqual(3, result.RulesChecked.Count, "schema, EN 16931, XRechnung");
        }
    }

    [TestMethod]
    public void AFindingHasRuleLineAndHintAndKeepsTheOfficialText()
    {
        var result = Checker.Check(Ubl.Replace("<cbc:BuyerReference>", "\n<!-- none -->\n<!--").Replace("</cbc:BuyerReference>", "-->"));
        var finding = result.Findings.Single(f => f.RuleId == "BR-DE-15");
        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(finding.IsBlocking);
        StringAssert.Contains(finding.Message, "[BR-DE-15]");
        Assert.IsNotNull(finding.Hint);
        Assert.IsNotNull(finding.HintGerman);
        Assert.AreNotEqual(finding.Hint, finding.Message);
        Assert.AreEqual(2, finding.Line);
        Assert.AreEqual("/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]", finding.Location);
    }

    [TestMethod]
    public void WrongFormatStopsBeforeTheRules()
    {
        var result = Checker.Check(Ubl.Replace("<cbc:IssueDate>", "<cbc:IssueDate>x"));
        Assert.IsFalse(result.IsValid);
        Assert.IsFalse(result.SchemaValid);
        Assert.IsTrue(result.FormatErrors.Any(f => f.RuleId.StartsWith("cvc-", StringComparison.Ordinal)));
        Assert.IsFalse(result.RuleFindings.Any());
    }

    [TestMethod]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC")]
    [DataRow("urn:example:unknown", "urn:example:unknown")]
    [DataRow(XRechnung + "\u00A0", "xrechnung")]
    public void AnUnknownProfileIsNotAVerdict(string profile, string named)
    {
        var result = Checker.Check(Ubl.Replace(XRechnung, profile).Replace("<cbc:BuyerReference>", "<!--").Replace("</cbc:BuyerReference>", "-->").Replace("Berlin", ""));
        Assert.IsFalse(result.IsValid);
        Assert.IsNull(result.Scenario);
        StringAssert.Contains(result.Error, named);
        Assert.IsTrue(result.Findings.All(f => f.IsAdvisory && !f.IsBlocking));
    }

    [TestMethod]
    public void TheProfileIsReadAsTheRulesReadIt()
    {
        var split = XRechnung.Insert(10, "<!-- split -->").Insert(3, "<![CDATA[]]>");
        Assert.IsTrue(Checker.Check(Ubl.Replace(XRechnung, split)).IsValid);
        Assert.AreEqual(XRechnung, Checker.Check(Ubl.Replace(XRechnung, "\n " + split + "\t")).ProfileId);
    }

    // Expected values: what the XML parser of Java 21 makes of the byte.
    [TestMethod]
    [DataRow("ISO-8859-9", 0xFD, 'ı')]
    [DataRow("windows-1254", 0x80, '€')]
    [DataRow("IBM850", 0x81, 'ü')]
    [DataRow("cp437", 0xE1, 'ß')]
    [DataRow("ISO-8859-15", 0xA4, '€')]
    [DataRow("windows-1250", 0x9C, 'ś')]
    [DataRow("MacRoman", 0x8A, 'ä')]
    [DataRow("KOI8-R", 0xC1, 'а')]
    public void OldEncodings(string name, int code, char expected)
    {
        var bytes = Encoding.Latin1.GetBytes(Ubl.Replace("UTF-8", name));
        var document = Pipeline.InvoiceDocument.FromBytes(Encoding.Latin1.GetBytes($"<?xml version=\"1.0\" encoding=\"{name}\"?><a>").Append((byte)code)
            .Concat(Encoding.Latin1.GetBytes("</a>")).ToArray());
        Assert.AreEqual(expected.ToString(), document.Tree.DocumentElement!.FirstChild!.StringValue);
        Assert.IsTrue(Checker.Check(new MemoryStream(bytes)).IsValid);
    }

    [TestMethod]
    public void AsciiMeansAscii()
    {
        // GetBytes puts question marks in place of all other characters.
        var ascii = Encoding.ASCII.GetBytes(Ubl.Replace("UTF-8", "US-ASCII"));
        Assert.IsTrue(Checker.Check(new MemoryStream(ascii)).IsValid);
        var text = Encoding.ASCII.GetString(ascii).Replace("</Invoice>", "<!--ä--></Invoice>");
        var result = Checker.Check(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        Assert.IsNotNull(result.Error);
        StringAssert.Contains(result.Findings.Single().Message, "US-ASCII");
        Assert.AreEqual(text[..text.IndexOf('ä')].Count(c => c == '\n') + 1, result.Findings.Single().Line);
    }

    [TestMethod]
    public void WideEncodingsAreReadAsByTheOfficialChecker()
    {
        // Seen with KoSIT 1.6.3 on the same bytes.
        bool Reads(Encoding encoding, string? name)
        {
            var text = name is null ? Ubl[(Ubl.IndexOf("?>", StringComparison.Ordinal) + 3)..] : Ubl.Replace("UTF-8", name);
            return Checker.Check(new MemoryStream(encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray())).IsValid;
        }
        foreach (var mark in new[] { true, false })
        {
            var (big32, little32) = (new UTF32Encoding(true, mark), new UTF32Encoding(false, mark));
            Assert.AreEqual(!mark, Reads(big32, "UTF-32"));
            Assert.AreEqual(!mark, Reads(big32, null));
            Assert.AreEqual(!mark, Reads(little32, null));
            Assert.IsFalse(Reads(little32, "UTF-32"));
            Assert.IsFalse(Reads(big32, "UTF-8"));
            foreach (var bigEndian in new[] { true, false })
            {
                Assert.IsTrue(Reads(new UnicodeEncoding(bigEndian, mark), "UTF-16"));
                Assert.AreEqual(mark, Reads(new UnicodeEncoding(bigEndian, mark), null));
                Assert.IsFalse(Reads(new UnicodeEncoding(bigEndian, mark), "ISO-8859-1"));
            }
        }
    }

    [TestMethod]
    public void LettersOfAPdfInACommentDoNotMakeAPdf()
    {
        Assert.IsFalse(EmbeddedInvoice.IsPdf(Encoding.UTF8.GetBytes("\uFEFF<?xml version=\"1.0\"?><!--%PDF- --><a/>")));
        Assert.IsTrue(EmbeddedInvoice.IsPdf(Encoding.UTF8.GetBytes("junk\n%PDF-1.7")));
    }

    [TestMethod]
    [DataRow("&#1;", true)]
    [DataRow("&#x1F;", true)]
    [DataRow("\u0085", true)]
    [DataRow("\u2028", true)]
    [DataRow("<![CDATA[&#0;]]>", true)]
    [DataRow("<!--&#0;-->", true)]
    [DataRow("&#1", false)]
    [DataRow("&#", false)]
    [DataRow("<!--", false)]
    [DataRow("&#0;", false)]
    [DataRow("&#xFFFE;", false)]
    [DataRow("&#xD800;", false)]
    [DataRow("&#x110000;", false)]
    [DataRow("&#99999999999;", false)]
    [DataRow("\u0001", false)]
    [DataRow("\u0080", false)]
    public void Xml11HasMoreCharacters(string text, bool accepted)
    {
        var xml = Ubl.Replace("version=\"1.0\"", "version=\"1.1\"").Replace("</Invoice>", "<!--x--></Invoice>");
        xml = xml.Insert(xml.IndexOf("<cbc:Note>", StringComparison.Ordinal) + 10, text);
        foreach (var result in new[] { Checker.Check(xml), Checker.Check(new MemoryStream(Encoding.UTF8.GetBytes(xml))),
            Checker.Check(new MemoryStream(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(xml.Replace("UTF-8", "UTF-16"))).ToArray())) })
        {
            Assert.AreEqual(accepted, result.Error is null, result.Error);
            Assert.AreEqual(accepted, result.IsValid);
        }
        Assert.IsNotNull(Checker.Check(xml.Replace("version=\"1.1\"", "version=\"1.0\"").Insert(xml.IndexOf("<cbc:Note>", StringComparison.Ordinal) + 10, "&#1;")).Error);
    }

    [TestMethod]
    [DataRow("utf-8")]
    [DataRow("utf-16")]
    [DataRow("iso-8859-1")]
    [DataRow("windows-1252")]
    public void EncodingsOfRealFiles(string name)
    {
        var encoding = name == "windows-1252" ? Encoding.Latin1 : Encoding.GetEncoding(name);
        var bytes = encoding.GetPreamble().Concat(encoding.GetBytes(Ubl.Replace("UTF-8", name))).ToArray();
        var result = Checker.Check(new MemoryStream(bytes));
        Assert.IsTrue(result.IsValid, result.Error + string.Join("\n", result.Findings));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not xml")]
    [DataRow("<a>")]
    [DataRow("<a>&undefined;</a>")]
    [DataRow("<a/><b/>")]
    [DataRow("{\"json\":1}")]
    [DataRow("%PDF-1.7")]
    [DataRow("<?xml version=\"1.1\"?><a>&#")]
    [DataRow("<?xml version=\"1.1\"?><a>&")]
    [DataRow("<?xml version=\"1.1\"?><!--")]
    public void UnreadableInputIsAResultNotAnException(string input)
    {
        foreach (var result in new[] { Checker.Check(input), Checker.Check(new MemoryStream(Encoding.UTF8.GetBytes(input))) })
        {
            Assert.IsFalse(result.IsValid);
            Assert.IsNotNull(result.Error);
            Assert.AreEqual(1, result.Findings.Count);
        }
    }

    [TestMethod]
    public void RulesFromAFolder()
    {
        var folder = Directory.CreateTempSubdirectory("resibo").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "own.sch"), """
                <schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
                  <ns prefix="u" uri="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>
                  <ns prefix="cbc" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"/>
                  <pattern><rule context="/u:Invoice">
                    <assert id="OWN-1" flag="warning" test="false()">Seen <value-of select="cbc:ID"/></assert>
                    <assert id="OWN-2" test="cbc:Note = 'x'">No flag means error</assert>
                  </rule></pattern>
                </schema>
                """);
            var result = new InvoiceChecker(RuleSet.FromDirectory(folder)).Check(Ubl);
            CollectionAssert.AreEqual(new[] { "OWN-1 Warning", "OWN-2 Error" }, result.Findings.Select(f => $"{f.RuleId} {f.Severity}").ToArray());
            Assert.IsFalse(result.IsValid);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
