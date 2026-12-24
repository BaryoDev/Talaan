using Microsoft.VisualStudio.TestTools.UnitTesting;
using EveryInvoice.Cli;
using EveryInvoice.Rules;

namespace EveryInvoice.Validation.Tests;

[TestClass]
public class FacturXTests
{
    private const string En16931 = "urn:cen.eu:en16931:2017";
    private const string Basic = En16931 + "#compliant#urn:factur-x.eu:1p0:basic";
    private const string Extended = En16931 + "#conformant#urn:factur-x.eu:1p0:extended";

    // The generated test invoice declares an XRechnung profile; only the profile id is changed.
    private static string WithProfile(string id) => System.Text.RegularExpressions.Regex.Replace(TestFiles.Text("cii.xml"),
        "(<ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>)[^<]*", m => m.Groups[1].Value + id);

    [TestMethod]
    [DataRow("2026-01-01", "facturx-2.5.2")]
    [DataRow("2026-09-01", "facturx-2.5.2")]
    [DataRow("2027-01-03", "facturx-2.5.2")]
    [DataRow("2027-01-04", "facturx-2.6")]
    [DataRow("2030-01-01", "facturx-2.6")]
    public void TheDayDecidesTheVersion(string day, string id)
    {
        Assert.AreEqual(id, FacturXRules.For(DateTime.Parse(day)).Id);
        Assert.AreEqual(id, FacturXRules.For(DateTime.Parse(day).AddHours(23.9)).Id);
    }

    [TestMethod]
    public void CurrentIsTheVersionOfToday() => Assert.AreEqual(FacturXRules.For(DateTime.Today).Id, FacturXRules.Current.Id);

    [TestMethod]
    [DataRow("urn:factur-x.eu:1p0:minimum", "ZUGFeRD / Factur-X MINIMUM")]
    [DataRow("urn:factur-x.eu:1p0:basicwl", "ZUGFeRD / Factur-X BASIC WL")]
    [DataRow(Basic, "ZUGFeRD / Factur-X BASIC")]
    [DataRow(Extended, "ZUGFeRD / Factur-X EXTENDED")]
    [DataRow(En16931, "EN16931 (CII)")]
    [DataRow("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0", "EN16931 XRechnung (CII)")]
    public void TogetherWithTheGermanRulesEveryProfileFindsItsRules(string profile, string scenario)
    {
        foreach (var version in FacturXRules.All)
        {
            var result = new InvoiceChecker(GermanRules.Current, version).Check(WithProfile(profile));
            Assert.AreEqual(scenario, result.Scenario);
            Assert.IsNull(result.Error);
            Assert.IsTrue(result.RulesChecked.Count >= 2);
        }
    }

    // The German conditions compare pieces of text, the Factur-X rules the id as a whole. Where the
    // official German checker cannot choose, the Factur-X rules must not call the invoice valid.
    [TestMethod]
    [DataRow("urn:cen.eu:<!-- c -->en16931:2017")]
    [DataRow("urn:cen.eu:en16931:201<?p x?>7")]
    public void AnIdTheGermanCheckerCannotReadIsNotPassedOn(string id)
    {
        var xml = WithProfile(id);
        Assert.IsTrue(RuleSets.Create("by-profile", null).Check(WithProfile(En16931)).IsValid);
        foreach (var name in new[] { "by-profile", "auto" })
        {
            var result = RuleSets.Create(name, null).Check(xml);
            Assert.IsFalse(result.IsValid, name);
            Assert.IsNull(result.Scenario, name);
            Assert.AreEqual(En16931, result.ProfileId);
            StringAssert.Contains(result.Error, "The id is split");
        }
        // Asked for by name, the Factur-X rules still check it.
        foreach (var name in new[] { "facturx-2.5.2", "facturx-2.6" })
            Assert.IsTrue(RuleSets.Create(name, null).Check(xml).IsValid, name);
    }

    [TestMethod]
    public void WhiteSpaceAroundTheIdIsRejectedByBoth()
    {
        foreach (var name in new[] { "by-profile", "auto", "facturx-2.5.2", "facturx-2.6" })
            Assert.IsFalse(RuleSets.Create(name, null).Check(WithProfile(" urn:cen.eu:en16931:2017\n")).IsValid, name);
    }

    [TestMethod]
    [DataRow("urn:cen.eu:en16931:2017#compliant#<!-- c -->urn:factur-x.eu:1p0:basic")]
    [DataRow(" urn:factur-x.eu:1p0:basicwl ")]
    public void OtherProfilesAreStillReadAsAWhole(string id) =>
        StringAssert.StartsWith(RuleSets.Create("by-profile", null).Check(WithProfile(id)).Scenario, "ZUGFeRD / Factur-X BASIC");

    [TestMethod]
    public void TheCodeListsBesideTheRulesAreRead()
    {
        // The EXTENDED rules look codes up in FACTUR-X_EXTENDED_codedb.xml.
        var checker = new InvoiceChecker(FacturXRules.Version2_5_2);
        var good = checker.Check(WithProfile(Extended));
        var bad = checker.Check(WithProfile(Extended).Replace(">VAT</ram:TypeCode>", ">XXX</ram:TypeCode>"));
        Assert.IsNull(good.Error);
        Assert.IsNull(bad.Error);
        Assert.IsTrue(bad.Findings.Count > good.Findings.Count);
    }

    [TestMethod]
    public void SingleFilesUseTheProfileAndABatchRepeatsTheGermanChecker()
    {
        Assert.AreEqual("ZUGFeRD / Factur-X BASIC", RuleSets.Create("by-profile", null).Check(WithProfile(Basic)).Scenario);
        Assert.IsNull(RuleSets.Create(null, null).Check(WithProfile(Basic)).Scenario);
        Assert.IsNull(RuleSets.Create("auto", null).Check(WithProfile(Basic)).Scenario);
    }
}
