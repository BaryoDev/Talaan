using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Xml.XPath;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace s2industries.ZUGFeRD.Test;

/// <summary>One test for each group of changes in docs/differences-from-zugferd-csharp.md.</summary>
[TestClass]
public class ResiboFixesTests
{
    private const string Header = "/*/*[local-name()='SupplyChainTradeTransaction']/*[local-name()='ApplicableHeaderTrade";

    private static InvoiceDescriptor Scenario(string name)
    {
        return Compat.New.Scenarios.All().First(s => s.Key == name).Value();
    }

    private static string Save(InvoiceDescriptor invoice, Profile profile, ZUGFeRDFormats format = ZUGFeRDFormats.CII, ZUGFeRDVersion version = ZUGFeRDVersion.Version23)
    {
        MemoryStream stream = new MemoryStream();
        invoice.Save(stream, version, profile, format);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
    }

    private static InvoiceDescriptor Load(string xml)
    {
        return InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)));
    }

    /// <summary>The text of all elements with this local name.</summary>
    private static string[] Values(string xml, string name)
    {
        return XDocument.Parse(xml).Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value).ToArray();
    }

    private static int Count(string xml, string path)
    {
        return XDocument.Parse(xml).XPathSelectElements(path).Count();
    }

    [TestMethod]
    [DataRow("tr-TR")]
    [DataRow("ar-SA")]
    [DataRow("th-TH")]
    [DataRow("fa-IR")]
    [DataRow("de-DE")]
    public void OutputDoesNotDependOnTheCulture(string culture)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        List<string> results = new List<string>();
        try
        {
            foreach (CultureInfo current in new[] { CultureInfo.InvariantCulture, new CultureInfo(culture) })
            {
                CultureInfo.CurrentCulture = current;
                StringBuilder all = new StringBuilder();
                foreach (string name in new[] { "allowances", "references", "attachments", "all-parties", "cash-discount-terms", "line-details", "prepaid-rounding", "credit-note-full" })
                {
                    foreach (string xml in new[]
                             {
                                 Save(Scenario(name), Profile.Comfort, ZUGFeRDFormats.CII, ZUGFeRDVersion.Version1), Save(Scenario(name), Profile.Extended, ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20),
                                 Save(Scenario(name), Profile.Extended), Save(Scenario(name), Profile.XRechnung), Save(Scenario(name), Profile.XRechnung, ZUGFeRDFormats.UBL)
                             })
                    {
                        all.Append(xml).Append(Save(Load(xml), Profile.XRechnung));
                    }
                }
                results.Add(all.ToString());
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
        Assert.AreEqual(results[0], results[1]);
    }

    [TestMethod]
    public void MinimumHasOnlyElementsOfItsSchema()
    {
        string xml = Save(Scenario("all-parties"), Profile.Minimum);
        Assert.AreEqual(0, Count(xml, Header + "Agreement']/*[local-name()='BuyerTradeParty']/*[local-name()='PostalTradeAddress']"));
        Assert.AreEqual(0, Values(xml, "CityName").Length);
        Assert.AreEqual(0, Values(xml, "SellerTaxRepresentativeTradeParty").Length);
        Assert.AreEqual(0, Values(xml, "ApplicableTradeTax").Length);
        CollectionAssert.AreEqual(new[] { "DE" }, Values(xml, "CountryID"));
    }

    [TestMethod]
    public void DeliveryIsWrittenEvenIfEmpty()
    {
        InvoiceDescriptor invoice = Scenario("standard");
        invoice.ActualDeliveryDate = null;
        Assert.AreEqual(1, Values(Save(invoice, Profile.Comfort), "ApplicableHeaderTradeDelivery").Length);
    }

    [TestMethod]
    public void ServiceChargesBecomeChargesOutsideExtended()
    {
        InvoiceDescriptor invoice = Scenario("logistics-charge");
        Assert.AreEqual(1, Values(Save(invoice, Profile.Extended), "SpecifiedLogisticsServiceCharge").Length);
        foreach (string xml in new[] { Save(invoice, Profile.Comfort), Save(invoice, Profile.XRechnung), Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL) })
        {
            Assert.AreEqual(0, Values(xml, "SpecifiedLogisticsServiceCharge").Length);
            TradeCharge charge = Load(xml).GetTradeCharges().Single();
            Assert.AreEqual(5.80m, charge.ActualAmount);
            Assert.AreEqual("Versandkosten", charge.Reason);
            Assert.AreEqual(19m, charge.Tax.Percent);
        }
    }

    [TestMethod]
    public void CategoryOutsideScopeHasNoRate()
    {
        InvoiceDescriptor invoice = Scenario("outside-scope-allowance");
        string cii = Save(invoice, Profile.Comfort);
        Assert.AreEqual(0, Count(cii, "//*[local-name()='CategoryTradeTax']/*[local-name()='RateApplicablePercent']"));
        string ubl = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.AreEqual(0, Count(ubl, "//*[local-name()='AllowanceCharge' or local-name()='Item']//*[local-name()='Percent']"));
        Assert.AreEqual(1, Count(ubl, "//*[local-name()='TaxSubtotal']//*[local-name()='Percent']"));
    }

    [TestMethod]
    public void QuantitiesKeepTheirDecimals()
    {
        InvoiceDescriptor invoice = Scenario("standard");
        invoice.TradeLineItems[0].BilledQuantity = 1.23456789m;
        foreach (ZUGFeRDFormats format in new[] { ZUGFeRDFormats.CII, ZUGFeRDFormats.UBL })
        {
            Assert.AreEqual(1.23456789m, Load(Save(invoice, Profile.XRechnung, format)).TradeLineItems[0].BilledQuantity);
        }
    }

    [TestMethod]
    public void LatePaymentTermsAreText()
    {
        string xml = Save(Scenario("cash-discount-terms"), Profile.XRechnung);
        StringAssert.Contains(xml, "#SKONTO#TAGE=14#PROZENT=2.25#");
        StringAssert.Contains(xml, "Verzugszinsen nach 30 Tagen: 5.00 %");
        Assert.IsFalse(xml.Contains("#VERZUG#", StringComparison.Ordinal));
    }

    [TestMethod]
    public void MissingReasonCodesStayMissing()
    {
        InvoiceDescriptor invoice = Scenario("allowances");
        foreach (string xml in new[]
                 {
                     Save(invoice, Profile.Comfort, ZUGFeRDFormats.CII, ZUGFeRDVersion.Version20), Save(invoice, Profile.Comfort), Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL)
                 })
        {
            InvoiceDescriptor loaded = Load(Regex.Replace(xml, "<(\\w+:(AllowanceCharge)?ReasonCode)>[^<]*</\\1>", ""));
            Assert.AreEqual("Treuerabatt", loaded.GetTradeAllowances().Single().Reason);
            Assert.IsNull(loaded.GetTradeAllowances().Single().ReasonCode);
            Assert.IsNull(loaded.GetTradeCharges().Single().ReasonCode);
        }
    }

    [TestMethod]
    public void UblSubLinesAreWrittenOnceAndReadBack()
    {
        InvoiceDescriptor invoice = Scenario("sub-lines");
        invoice.TradeLineItems[1].AddApplicableProductCharacteristic("Farbe", "rot"); // line 1.1
        string xml = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.AreEqual(1, Values(xml, "InvoiceLine").Length);
        Assert.AreEqual(3, Values(xml, "SubInvoiceLine").Length);

        InvoiceDescriptor loaded = Load(xml);
        CollectionAssert.AreEqual(new[] { "1", "1.1", "1.2", "1.2.1" }, loaded.TradeLineItems.Select(l => l.AssociatedDocument.LineID).ToArray());
        CollectionAssert.AreEqual(new[] { 0, 1, 0, 0 }, loaded.TradeLineItems.Select(l => l.ApplicableProductCharacteristics.Count).ToArray());
    }

    [TestMethod]
    public void CreditNotesAreRecognisedWithAnyPrefix()
    {
        string xml = Save(Scenario("credit-note-full"), Profile.XRechnung, ZUGFeRDFormats.UBL);
        StringAssert.Contains(xml, "<ubl:CreditNote");
        xml = xml.Replace("<ubl:", "<cn:").Replace("</ubl:", "</cn:").Replace("xmlns:ubl=", "xmlns:cn=");
        InvoiceDescriptor loaded = Load(xml);
        Assert.AreEqual(InvoiceType.CreditNote, loaded.Type);
        Assert.AreEqual(1, loaded.TradeLineItems.Count);
        Assert.AreEqual("P-400", loaded.SpecifiedProcuringProject.ID);
        Assert.AreEqual(new DateTime(2026, 2, 14), loaded.GetTradePaymentTerms().First().DueDate);
    }

    [TestMethod]
    public void UblHasNoEmptyElements()
    {
        foreach (KeyValuePair<string, Func<InvoiceDescriptor>> scenario in Compat.New.Scenarios.All())
        {
            XDocument document = XDocument.Parse(Save(scenario.Value(), Profile.XRechnung, ZUGFeRDFormats.UBL));
            XElement? empty = document.Descendants().FirstOrDefault(e => !e.HasElements && String.IsNullOrWhiteSpace(e.Value));
            Assert.IsNull(empty, scenario.Key + ": " + empty);
        }
    }

    [TestMethod]
    public void TaxRepresentativeAndAccountingCostSurviveUbl()
    {
        InvoiceDescriptor loaded = Load(Save(Scenario("all-parties"), Profile.XRechnung, ZUGFeRDFormats.UBL));
        Assert.AreEqual("Steuervertretung GmbH", loaded.SellerTaxRepresentative.Name);
        Assert.AreEqual("DE111111125", loaded.SellerTaxRepresentativeTaxRegistration.Single().No);

        loaded = Load(Save(Scenario("line-details"), Profile.XRechnung, ZUGFeRDFormats.UBL));
        Assert.AreEqual("KST-1", loaded.TradeLineItems[0].ReceivableSpecifiedTradeAccountingAccounts.Single().TradeAccountID);
    }

    [TestMethod]
    public void BasicWlCanBeSavedToAFile()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            Scenario("standard").Save(path, ZUGFeRDVersion.Version23, Profile.BasicWL);
            Assert.AreEqual(Profile.BasicWL, InvoiceDescriptor.Load(path).Profile);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Zugferd1HasTheOrderOfItsSchema()
    {
        string xml = Save(Scenario("references"), Profile.Extended, ZUGFeRDFormats.CII, ZUGFeRDVersion.Version1);
        Assert.IsTrue(xml.IndexOf("<ram:PaymentReference>", StringComparison.Ordinal) < xml.IndexOf("<ram:InvoiceCurrencyCode>", StringComparison.Ordinal));
    }
}
