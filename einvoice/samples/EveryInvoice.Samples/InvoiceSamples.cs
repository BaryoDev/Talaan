using s2industries.ZUGFeRD;

namespace EveryInvoice.Samples;

/// <summary>Creating, saving and reading invoices as XML.</summary>
[TestClass]
public class InvoiceSamples
{
    #region create
    public static InvoiceDescriptor CreateInvoice()
    {
        var date = new DateTime(2027, 1, 15);
        var invoice = InvoiceDescriptor.CreateInvoice("2027-0042", date, CurrencyCodes.EUR);
        invoice.ActualDeliveryDate = date;

        // BT-23, needed by XRechnung. This is the usual value.
        invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";

        // BT-10. A public buyer in Germany gives you a Leitweg-ID for this field.
        invoice.ReferenceOrderNo = "04011000-12345-03";

        invoice.SetSeller("Nordufer Werkzeuge GmbH", "24103", "Kiel", "Hafenstr. 7", CountryCodes.DE);
        invoice.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        invoice.SetSellerContact("Mara Voss", emailAddress: "rechnung@nordufer.example", phoneno: "+49 431 5550100");
        invoice.SetSellerElectronicAddress("rechnung@nordufer.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);

        invoice.SetBuyer("Stadt Birkenau am See", "12345", "Birkenau am See", "Rathausplatz 1", CountryCodes.DE);
        invoice.SetBuyerElectronicAddress("eingang@birkenau.example", ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp);

        invoice.AddTradeLineItem("Cordless drill, 18 V", netUnitPrice: 149.50m, QuantityCodes.H87,
            billedQuantity: 2, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19);

        invoice.AddApplicableTradeTax(basisAmount: 299.00m, percent: 19, taxAmount: 56.81m, TaxTypes.VAT, TaxCategoryCodes.S);
        invoice.SetTotals(lineTotalAmount: 299.00m, taxBasisAmount: 299.00m, taxTotalAmount: 56.81m,
            grandTotalAmount: 355.81m, duePayableAmount: 355.81m);

        invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
        invoice.AddCreditorFinancialAccount(iban: "DE89370400440532013000", bic: null);
        invoice.AddTradePaymentTerms("Payable within 30 days", dueDate: date.AddDays(30));
        return invoice;
    }
    #endregion

    /// <summary>The same invoice as XML, for the other samples.</summary>
    public static string CreateXml(Action<InvoiceDescriptor>? change = null)
    {
        var invoice = CreateInvoice();
        change?.Invoke(invoice);
        using var stream = new MemoryStream();
        invoice.Save(stream, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    [TestMethod]
    public void SaveAndLoad()
    {
        using var folder = new WorkFolder();

        #region save
        InvoiceDescriptor invoice = CreateInvoice();

        // XRechnung, in one of its two XML formats
        invoice.Save("xrechnung-ubl.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        invoice.Save("xrechnung-cii.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);

        // ZUGFeRD / Factur-X, profile EN 16931 (called Comfort here)
        invoice.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);
        #endregion

        #region load
        InvoiceDescriptor loaded = InvoiceDescriptor.Load("xrechnung-ubl.xml");

        Console.WriteLine($"{loaded.InvoiceNo} from {loaded.Seller.Name}: {loaded.DuePayableAmount} {loaded.Currency}");
        foreach (TradeLineItem line in loaded.TradeLineItems)
            Console.WriteLine($"{line.BilledQuantity} x {line.Name}");
        #endregion

        Assert.AreEqual("2027-0042", loaded.InvoiceNo);
        Assert.AreEqual(355.81m, loaded.DuePayableAmount);
        foreach (var file in new[] { "xrechnung-ubl.xml", "xrechnung-cii.xml", "factur-x.xml" })
            CheckSamples.AssertPasses(File.ReadAllText(file));
    }

    [TestMethod]
    public void Correct()
    {
        using var folder = new WorkFolder();

        #region correct
        InvoiceDescriptor correction = CreateInvoice();
        correction.InvoiceNo = "2027-0051";

        // 384, a corrected invoice (Rechnungskorrektur). For a credit note use InvoiceType.CreditNote, code 381.
        correction.Type = InvoiceType.Correction;
        correction.AddInvoiceReferencedDocument("2027-0042", new DateTime(2027, 1, 15));

        correction.Save("correction.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        #endregion

        CheckSamples.AssertPasses(File.ReadAllText("correction.xml"));
        StringAssert.Contains(File.ReadAllText("correction.xml"), ">384<");
    }

    [TestMethod]
    public void ReadUntrusted()
    {
        using var folder = new WorkFolder();
        File.WriteAllText("incoming.xml", "<!DOCTYPE x [<!ENTITY a SYSTEM 'file:///etc/passwd'>]><x>&a;</x>");

        #region load-untrusted
        InvoiceDescriptor? invoice = null;
        try
        {
            invoice = InvoiceDescriptor.Load("incoming.xml");
        }
        catch (Exception e)
        {
            // Not XML, a DTD, an unknown format, or a value that cannot be read.
            Console.Error.WriteLine($"Not a readable invoice: {e.Message}");
        }
        #endregion

        Assert.IsNull(invoice);
    }
}
