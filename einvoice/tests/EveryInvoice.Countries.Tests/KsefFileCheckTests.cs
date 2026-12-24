using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Ksef;
using EveryInvoice.Rules;
using EveryInvoice.Validation;

namespace EveryInvoice.Countries.Tests;

/// <summary>Each sentence of the ministry's list of file checks that can be checked offline.</summary>
[TestClass]
public class KsefFileCheckTests
{
    private static readonly InvoiceChecker Checker = new(PolishRules.Fa3);
    private static readonly string Good = Fa3Samples.Simple().Text();

    private static CheckResult Check(string xml) => Check(Encoding.UTF8.GetBytes(xml));

    private static CheckResult Check(byte[] bytes) => Checker.Check(new MemoryStream(bytes));

    private static void Rejected(string rule, CheckResult result)
    {
        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Findings.Any(f => f.RuleId == rule), string.Join("\n", result.Findings));
    }

    [TestMethod]
    public void AnOrdinaryInvoicePasses()
    {
        var result = Check(Good);
        Assert.IsTrue(result.IsValid, string.Join("\n", result.Findings) + result.Error);
        Assert.IsEmpty(result.Findings);
        Assert.AreEqual("KSeF FA(3)", result.Scenario);
        Assert.HasCount(2, result.RulesChecked);
        Assert.IsTrue(Checker.Check(Good).IsValid);
    }

    [TestMethod]
    public void ByteOrderMark() => Rejected("KSEF-BOM", Check(new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(Good)).ToArray()));

    [TestMethod]
    public void OtherEncodings()
    {
        Rejected("KSEF-ENCODING", Check(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(Good.Replace("utf-8", "utf-16"))).ToArray()));
        Rejected("KSEF-ENCODING", Check(Good.Replace("utf-8", "us-ascii").Replace("ł", "l").Replace("ó", "o")));
        Rejected("KSEF-ENCODING", Check(Encoding.Latin1.GetBytes(Good.Replace("utf-8", "iso-8859-1"))));
        Assert.IsTrue(Check(Good.Substring(Good.IndexOf("?>") + 2)).IsValid, "The declaration is optional.");
        Assert.IsTrue(Check(Good.Replace("\"utf-8\"", "'UTF-8'")).IsValid);
    }

    [TestMethod]
    public void ProcessingInstructions()
    {
        Rejected("KSEF-PI", Check(Good.Replace("<Faktura", "<?xml-stylesheet href=\"x.xsl\"?><Faktura")));
        Rejected("KSEF-PI", Check(Good.Replace("<Fa>", "<Fa><?x?>")));
        Rejected("KSEF-PI", Check(Good + "<?x?>"));
    }

    [TestMethod]
    [DataRow(0x7F, true)]
    [DataRow(0x84, true)]
    [DataRow(0x85, false)]
    [DataRow(0x86, true)]
    [DataRow(0x9F, true)]
    [DataRow(0xA0, false)]
    [DataRow(0xFDCF, false)]
    [DataRow(0xFDD0, true)]
    [DataRow(0xFDEF, true)]
    [DataRow(0xFDF0, false)]
    [DataRow(0x1FFFD, false)]
    [DataRow(0x1FFFE, true)]
    [DataRow(0x10FFFF, true)]
    [DataRow(0x1F600, false)]
    public void DiscouragedCharacters(int character, bool rejected)
    {
        var result = Check(Good.Replace("Usługa", "Usługa" + char.ConvertFromUtf32(character) + "x"));
        Assert.AreEqual(rejected, result.Findings.Any(f => f.RuleId == "KSEF-CHAR"), string.Join("\n", result.Findings));
        Assert.AreEqual(!rejected, result.IsValid);
    }

    [TestMethod]
    public void Size()
    {
        string Padded(string xml, int size) => xml + new string(' ', size - Encoding.UTF8.GetByteCount(xml));
        Assert.IsTrue(Check(Padded(Good, 1_000_000)).IsValid);
        Rejected("KSEF-SIZE", Check(Padded(Good, 1_000_001)));
        var attachment = Good.Replace("</Faktura>", "<Zalacznik><BlokDanych><MetaDane><ZKlucz>a</ZKlucz><ZWartosc>b</ZWartosc></MetaDane></BlokDanych></Zalacznik></Faktura>");
        Assert.IsTrue(Check(Padded(attachment, 3_000_000)).IsValid);
        Rejected("KSEF-SIZE", Check(Padded(attachment, 3_000_001)));
    }

    [TestMethod]
    public void NipCheckDigitOnlyCountsInProduction()
    {
        foreach (var nip in new[] { "5260250274", "1111111111" })
        {
            var wrong = Good.Replace(nip, nip.Substring(0, 9) + (char)('0' + (nip[9] - '0' + 1) % 10));
            Rejected("KSEF-NIP", Check(wrong));
            Assert.IsTrue(new InvoiceChecker(PolishRules.CreateFa3(KsefEnvironment.Test)).Check(wrong).IsValid);
        }
        var unit = Fa3Samples.Simple();
        unit.ThirdParties.Add(new Fa3ThirdParty { InternalId = "5260250275-12345", Name = "Oddział", Role = 2 });
        Rejected("KSEF-NIP", Check(unit.Text()));
    }

    [TestMethod]
    public void IssueDateInTheFutureIsAWarning()
    {
        var checker = new InvoiceChecker(PolishRules.CreateFa3(KsefEnvironment.Production, () => new DateTime(2026, 3, 1, 21, 59, 0, DateTimeKind.Utc)));
        var early = checker.Check(Good);
        Assert.AreEqual("KSEF-DATE", early.Findings.Single().RuleId);
        Assert.AreEqual(Severity.Warning, early.Findings[0].Severity);
        Assert.IsTrue(early.IsValid);
        checker = new InvoiceChecker(PolishRules.CreateFa3(KsefEnvironment.Production, () => new DateTime(2026, 3, 1, 22, 0, 0, DateTimeKind.Utc)));
        Assert.IsEmpty(checker.Check(Good).Findings);
    }

    [TestMethod]
    public void HostileOrForeignInput()
    {
        Assert.IsFalse(Check("<!DOCTYPE Faktura [<!ENTITY a \"b\">]>" + Good.Substring(Good.IndexOf("?>") + 2)).IsValid);
        Rejected("KSEF-XML-VERSION", Check(Good.Replace("version=\"1.0\"", "version=\"1.1\"")));
        Assert.IsFalse(Check(string.Concat(Enumerable.Repeat("<a>", 100_000))).IsValid);
        Assert.IsFalse(Check("").IsValid);
        var other = Check(Good.Replace("2025/06/25/13775", "2023/06/29/12648"));
        Assert.IsFalse(other.IsValid);
        Assert.IsNull(other.Scenario, "FA(2) is not FA(3).");
    }

    [TestMethod]
    public void SchemaErrorsAreReported()
    {
        var result = Check(Good.Replace("<P_2>FV/2026/03/17</P_2>", ""));
        Assert.IsFalse(result.IsValid);
        Assert.IsFalse(result.SchemaValid);
        Assert.IsTrue(result.Findings[0].IsFormatError);
        StringAssert.Contains(result.Findings[0].Message, "P_2");
    }
}
