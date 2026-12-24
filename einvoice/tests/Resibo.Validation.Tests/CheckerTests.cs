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
