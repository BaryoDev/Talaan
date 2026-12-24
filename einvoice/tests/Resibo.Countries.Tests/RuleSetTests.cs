using Microsoft.VisualStudio.TestTools.UnitTesting;
using Resibo.Rules;
using Resibo.Validation;
using Resibo.Validation.Pipeline;

namespace Resibo.Countries.Tests;

/// <summary>How the rule sets are named and which rules an invoice gets. The rules themselves are tested in RuleComparison.</summary>
[TestClass]
public class RuleSetTests
{
    private const string Cen = "urn:cen.eu:en16931:2017";

    [TestMethod]
    public void MissingRuleFilesSayWhereTheyBelong()
    {
        var folder = Path.Combine(Path.GetTempPath(), "resibo-no-rules");
        foreach (var load in new Func<RuleSet>[]
        {
            () => FrenchRules.Load(folder), () => FrenchRules.LoadFacturX(folder, "2.5.2"), () => FrenchRules.LoadFacturX(folder, "2.6"),
            () => BelgianRules.LoadUblBe(folder), () => BelgianRules.LoadPeppol(folder),
        })
            StringAssert.Contains(Assert.ThrowsExactly<DirectoryNotFoundException>(() => load()).Message, folder);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FrenchRules.LoadFacturX(folder, "2.4"));
    }

    [TestMethod]
    [TestCategory("Lab")]
    public void NamesForTheCommandLine()
    {
        var root = Lab.Require("rules");
        Assert.AreEqual("fr-ctc-1.4.0.04", FrenchRules.Load(root).Id);
        Assert.AreEqual("facturx-2.5.2", FrenchRules.LoadFacturX(root, "2.5.2").Id);
        Assert.AreEqual("facturx-2.6", FrenchRules.LoadFacturX(root, "2.6").Id);
        Assert.AreEqual("ubl.be-1.31", BelgianRules.LoadUblBe(root).Id);
        Assert.AreEqual("peppol-3.0.22", BelgianRules.LoadPeppol(root).Id);
        Assert.AreEqual("ksef-fa3", PolishRules.Fa3.Id);
    }

    [TestMethod]
    [TestCategory("Lab")]
    [DataRow(Cen, "France CTC, EN 16931 (CII)")]
    [DataRow(Cen + "#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr", "France CTC, EXTENDED-CTC-FR (CII)")]
    [DataRow("urn:factur-x.eu:1p0:basicwl", "France CTC, Factur-X BASIC WL")]
    [DataRow(Cen + "#conformant#urn:factur-x.eu:1p0:extended", "France CTC, Factur-X EXTENDED")]
    [DataRow("urn:factur-x.eu:1p0:minimum", null)]
    [DataRow(Cen + "#compliant#urn:factur-x.eu:1p0:basic", null)]
    public void FrenchRulesFollowTheDeclaredProfile(string profile, string? scenario)
    {
        var xml = "<r:CrossIndustryInvoice xmlns:r=\"" + En16931Files.CiiNamespace + "\" xmlns:a=\"urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100\">"
            + "<r:ExchangedDocumentContext><a:GuidelineSpecifiedDocumentContextParameter><a:ID>" + profile + "</a:ID></a:GuidelineSpecifiedDocumentContextParameter></r:ExchangedDocumentContext></r:CrossIndustryInvoice>";
        var document = InvoiceDocument.FromText(xml);
        Assert.AreEqual(scenario, FrenchRules.Load(Lab.Require("rules")).Scenarios.FirstOrDefault(s => s.Matches(document))?.Name);
    }
}
