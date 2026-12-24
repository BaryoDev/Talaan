using EveryInvoice.Ksef;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;

namespace EveryInvoice.Samples;

/// <summary>Rules of other countries.</summary>
[TestClass]
public class CountrySamples
{
    [TestMethod]
    public void Fetched()
    {
        // The rule files may not be passed on, so this only runs where they have been fetched.
        var here = Environment.GetEnvironmentVariable("EVERYINVOICE_RULES");
        if (string.IsNullOrEmpty(here) || !Directory.Exists(Path.Combine(here, "peppol", "3.0.22")))
            Assert.Inconclusive("Set EVERYINVOICE_RULES to a folder with fetched rules.");

        #region fetched-rules
        string folder = Environment.GetEnvironmentVariable("EVERYINVOICE_RULES")!;
        RuleSet peppol = BelgianRules.LoadPeppol(folder, "3.0.22");
        var checker = new InvoiceChecker(GermanRules.Current, peppol);
        #endregion

        Assert.IsNull(checker.Check(InvoiceSamples.CreateXml()).Error);
    }

    [TestMethod]
    public void Poland()
    {
        using var folder = new WorkFolder();
        InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();
        invoice.Currency = CurrencyCodes.PLN;
        invoice.SetSeller("Warsztat Kowalski sp. z o.o.", "00-001", "Warszawa", "ul. Prosta 1", CountryCodes.PL);
        invoice.SellerTaxRegistration.Clear();
        invoice.AddSellerTaxRegistration("PL5260250274", TaxRegistrationSchemeID.VA);
        invoice.SetBuyer("Sklep Nowak", "30-001", "Kraków", "ul. Długa 2", CountryCodes.PL);
        invoice.AddBuyerTaxRegistration("PL5250007738", TaxRegistrationSchemeID.VA);
        invoice.TradeLineItems[0].TaxPercent = 23;
        invoice.Taxes.Clear();
        invoice.AddApplicableTradeTax(299.00m, 23, 68.77m, TaxTypes.VAT, TaxCategoryCodes.S);
        invoice.SetTotals(299.00m, taxBasisAmount: 299.00m, taxTotalAmount: 68.77m, grandTotalAmount: 367.77m, duePayableAmount: 367.77m);

        #region poland
        ToFa3Result conversion = Fa3Converter.ToFa3(invoice, new Fa3Options { SystemInfo = "My shop 1.0" });

        // FA(3) and EN 16931 do not cover the same things. The notes say what was changed, assumed or left out.
        foreach (Fa3Note note in conversion.Notes)
            Console.WriteLine(note);

        using var xml = new MemoryStream();
        conversion.Invoice.Save(xml);
        xml.Position = 0;
        CheckResult result = new InvoiceChecker(PolishRules.Fa3).Check(xml);
        #endregion

        Assert.IsTrue(result.IsValid, string.Join("\n", result.Findings));
    }
}
