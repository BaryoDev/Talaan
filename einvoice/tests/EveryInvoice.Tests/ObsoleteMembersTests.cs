using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using s2industries.ZUGFeRD;

namespace EveryInvoice.Tests;

/// <summary>Members of ZUGFeRD-csharp 16.x and 17.x that 18.0.1 no longer has. Written as in projects on those versions.</summary>
[TestClass]
public class ObsoleteMembersTests
{
    private static InvoiceDescriptor Invoice()
    {
        return InvoiceDescriptor.CreateInvoice("A1", new DateTime(2026, 1, 31), CurrencyCodes.EUR);
    }

#pragma warning disable CS0618 // obsolete on purpose
    [TestMethod]
    public void AllowancesAndChargesOfTheDocument()
    {
        InvoiceDescriptor invoice = Invoice();
        invoice.AddTradeAllowanceCharge(true, 100m, CurrencyCodes.EUR, 10m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.Discount);
        invoice.AddTradeAllowanceCharge(false, 100m, CurrencyCodes.EUR, 5m, 5m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        invoice.AddTradeAllowanceCharge(isDiscount: true, basisAmount: 100m, currency: CurrencyCodes.EUR, actualAmount: 3m, chargePercentage: 3m,
            reason: "Treue", taxTypeCode: TaxTypes.VAT, taxCategoryCode: TaxCategoryCodes.S, taxPercent: 19m);

        InvoiceDescriptor expected = Invoice();
        expected.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.Discount);
        expected.AddTradeCharge(100m, CurrencyCodes.EUR, 5m, 5m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        expected.AddTradeAllowance(100m, CurrencyCodes.EUR, 3m, 3m, "Treue", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        AssertSame(expected, invoice);
        CollectionAssert.AreEqual(new[] { false, true, false }, invoice.GetTradeAllowanceCharges().Select(c => c.ChargeIndicator).ToArray());
    }

    [TestMethod]
    public void AllowancesAndChargesOfALine()
    {
        InvoiceDescriptor invoice = Invoice(), expected = Invoice();
        TradeLineItem line = invoice.AddTradeLineItem("1", "Holz", 10m, QuantityCodes.C62), other = expected.AddTradeLineItem("1", "Holz", 10m, QuantityCodes.C62);
        line.AddTradeAllowanceCharge(true, CurrencyCodes.EUR, 10m, 1m, "a").AddTradeAllowanceCharge(false, CurrencyCodes.EUR, 10m, 1m, 10m, "b")
            .AddSpecifiedTradeAllowanceCharge(true, CurrencyCodes.EUR, 10m, 1m, "c", AllowanceReasonCodes.Discount).AddSpecifiedTradeAllowanceCharge(false, CurrencyCodes.EUR, 10m, 1m, 10m, "d");
        other.AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, "a").AddTradeCharge(CurrencyCodes.EUR, 10m, 1m, 10m, "b")
            .AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 10m, 1m, "c", AllowanceReasonCodes.Discount).AddSpecifiedTradeCharge(CurrencyCodes.EUR, 10m, 1m, 10m, "d");
        AssertSame(expected, invoice);
        Assert.AreEqual(2, line.GetTradeAllowanceCharges().Count);
        CollectionAssert.AreEqual(new[] { "c", "d" }, line.GetSpecifiedTradeAllowanceCharges().Select(c => c.Reason).ToArray());
    }

    [TestMethod]
    public void LinesWithTheUnitBeforeThePrice()
    {
        decimal? price = 10m;
        InvoiceDescriptor invoice = Invoice(), expected = Invoice();
        invoice.AddTradeLineItem("7", "Holz", QuantityCodes.MTR, netUnitPrice: price, billedQuantity: 2, taxPercent: 19, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S);
        invoice.AddTradeLineItem(name: "Stahl", unitCode: QuantityCodes.KGM, netUnitPrice: price, unitQuantity: 100m, description: "rund", buyerOrderLineID: "4");
        expected.AddTradeLineItem("7", "Holz", 10m, QuantityCodes.MTR, billedQuantity: 2, taxPercent: 19, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S);
        expected.AddTradeLineItem("Stahl", 10m, QuantityCodes.KGM, "rund", 100m, buyerOrderLineID: "4");
        AssertSame(expected, invoice);

        // the price is mandatory, 0 would be an invented value
        Assert.ThrowsExactly<ArgumentNullException>(() => invoice.AddTradeLineItem("8", "Holz", QuantityCodes.MTR));
        Assert.ThrowsExactly<ArgumentNullException>(() => invoice.AddTradeLineItem("Holz", QuantityCodes.MTR, billedQuantity: 1));
        Assert.AreEqual(2, invoice.GetTradeLineItems().Count);
    }

    [TestMethod]
    public void SmallThings()
    {
        InvoiceDescriptor invoice = Invoice();
        TradeLineItem line = invoice.AddTradeLineItem("1", "Holz", 10m, QuantityCodes.C62);
        line.UnitQuantity = 5m;
        Assert.AreEqual(5m, line.NetQuantity);
        line.NetQuantity = null;
        Assert.IsNull(line.UnitQuantity);

        line.SetOrderReferencedDocument("B-1", new DateTime(2026, 1, 2));
        Assert.AreEqual("B-1", line.BuyerOrderReferencedDocument.ID);
        Assert.IsNull(line.BuyerOrderReferencedDocument.LineID);
        line.AddAdditionalReferencedDocument("D-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument);
        Assert.AreEqual("D-1", line.GetAdditionalReferencedDocuments().Single().ID);

        TradeLineItem comment = invoice.AddTradeLineCommentItem("2", "Hinweis");
        Assert.AreEqual("2", comment.AssociatedDocument.LineID);
        Assert.AreEqual("Hinweis", comment.AssociatedDocument.Notes.Single().Content);

        decimal? total = null;
        invoice.SetTotals(total, grandTotalAmount: 119m);
        Assert.IsNull(invoice.LineTotalAmount);
        Assert.AreEqual(119m, invoice.GrandTotalAmount);
        total = 100m;
        invoice.SetTotals(lineTotalAmount: total);
        Assert.AreEqual(100m, invoice.LineTotalAmount);

        invoice.Notes = new List<Note> { new Note("a") };
        invoice.SellerTaxRegistration = new List<TaxRegistration> { new TaxRegistration { No = "DE1", SchemeID = TaxRegistrationSchemeID.VA } };
        invoice.CreditorBankAccounts = new List<BankAccount> { new BankAccount { IBAN = "DE1" } };
        line.ApplicableProductCharacteristics = new List<ApplicableProductCharacteristic> { new ApplicableProductCharacteristic { Description = "Farbe", Value = "rot" } };
        Assert.AreEqual("a", invoice.Notes.Single().Content);

        List<string> messages = InvoiceValidator.Validate(invoice);
        CollectionAssert.AreEqual(InvoiceValidator.Validate(invoice, ZUGFeRDVersion.Version23).Messages, messages);
    }
#pragma warning restore CS0618

    /// <summary>
    /// Calls that compile with 18.0.1 must not reach an obsolete member. The compiler checks it: a use of one is an error in this project.
    /// </summary>
    [TestMethod]
    public void CodeFor1801KeepsItsMembers()
    {
        InvoiceDescriptor invoice = Invoice();
        invoice.SetTotals(100, 0, 0, 100, 19, 119, null, 119);
        invoice.SetTotals(lineTotalAmount: 100m, grandTotalAmount: null);
        invoice.SetTotals(default);
        invoice.AddTradeLineItem("Holz", 0, QuantityCodes.C62);
        invoice.AddTradeLineItem("Holz", 1, QuantityCodes.C62, "rund", 1, null, 2, 2);
        invoice.AddTradeLineItem(name: "Holz", netUnitPrice: 1, unitCode: QuantityCodes.C62, unitQuantity: 1, billedQuantity: 1);
        invoice.AddTradeLineItem(unitCode: QuantityCodes.C62, netUnitPrice: 1m, name: "Holz");
        invoice.AddTradeLineItem("20", "Holz", 0, QuantityCodes.C62);
        invoice.AddTradeLineItem("30", "Holz", 1, QuantityCodes.C62, null, null, null, 1);
        TradeLineItem line = invoice.AddTradeLineItem(lineID: "40", name: "Holz", netUnitPrice: 1, unitCode: QuantityCodes.C62, billedQuantity: 1);
        line.SetOrderReferencedDocument("B", null, "1");
        line.AddAdditionalReferencedDocument("D", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.IV);
        line.AddAdditionalReferencedDocument("D", AdditionalReferencedDocumentTypeCode.ReferenceDocument, name: "n");
        invoice.AddTradeLineCommentItem("Hinweis");
        invoice.AddTradeLineCommentItem(comment: "Hinweis", name: "n");
        invoice.AddTradeLineCommentItem(lineID: "90", comment: "Hinweis");
        Assert.IsNotNull(InvoiceValidator.Validate(invoice, ZUGFeRDVersion.Version23).Messages);
        InvoiceValidator.ValidateAndPrint(invoice, ZUGFeRDVersion.Version23);
        Assert.AreEqual(10, invoice.GetTradeLineItems().Count);
        Assert.AreEqual(0m, invoice.LineTotalAmount);
    }

    /// <summary>The column "Now" of the table in docs/en/switch-from-zugferd-csharp.md.</summary>
    [TestMethod]
    public void TheTableOfTheGuideCompiles()
    {
        InvoiceDescriptor invoice = Invoice();
        invoice.SetBuyer("Kunde AG", "10115", "Berlin", "Weg 2", CountryCodes.DE);
        CountryCodes? c = invoice.Buyer.Country;
        Assert.AreEqual("DE", c.ToString());
        Assert.IsTrue(Enum.TryParse("DE", out CountryCodes country) && country == c);

        TradeLineItem line = invoice.AddTradeLineItem("Wood", 9.9m, QuantityCodes.MTR, "round", 1, billedQuantity: 2);
        Assert.AreEqual(2m, line.BilledQuantity);
        invoice.AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S);
        line.AddTradeAllowance(CurrencyCodes.EUR, 10m, 1m, allowancePercentage: 5m, reason: "a");
        line.AddAdditionalReferencedDocument("4711", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.IV, new DateTime(2026, 1, 2));
        Assert.AreEqual(0, invoice.GetReceivableSpecifiedTradeAccountingAccounts().Count);

        (Enum Member, string Code)[] renamed =
        {
            (PaymentMeansTypeCodes.CreditTransferNonSEPA, "30"), (PaymentMeansTypeCodes.DebitTransferNonSEPA, "31"), (PaymentMeansTypeCodes.InstrumentNotDefined, "1"),
            (PaymentMeansTypeCodes.AchCredit, "2"), (PaymentMeansTypeCodes.AchDebit, "3"),
            (ElectronicAddressSchemeIdentifiers.ElectronicMailSmtp, "EM"), (ElectronicAddressSchemeIdentifiers.LeitwegId, "0204"), (ElectronicAddressSchemeIdentifiers.As2Exchange, "AS"),
            (ElectronicAddressSchemeIdentifiers.FileTransferProtocol, "AU"), (ElectronicAddressSchemeIdentifiers.OdetteFileTransferProtocol, "AN"),
            (ElectronicAddressSchemeIdentifiers.X400AddressForMailText, "AQ"), (InvoiceType.ReversalOfDebit, "457"), (InvoiceType.Correction, "384"),
            (GlobalIDSchemeIdentifiers.Odette, "0177"), (QuantityCodes.H18, "H18"), (QuantityCodes.KMT, "KMT"), (QuantityCodes.XOK, "XOK")
        };
        foreach ((Enum member, string code) in renamed)
        {
            CustomAttributeData? attribute = member.GetType().GetField(member.ToString())!.CustomAttributes.FirstOrDefault(a => a.AttributeType == typeof(EnumStringValueAttribute));
            Assert.AreEqual(code, attribute == null ? member.ToString() : ((IEnumerable<CustomAttributeTypedArgument>?)(attribute.ConstructorArguments[0].Value as IEnumerable<CustomAttributeTypedArgument>))?.First().Value ?? attribute.ConstructorArguments[0].Value);
        }
    }

    private static void AssertSame(InvoiceDescriptor expected, InvoiceDescriptor actual)
    {
        string[] texts = new[] { expected, actual }.Select(i =>
        {
            MemoryStream stream = new MemoryStream();
            i.Save(stream, ZUGFeRDVersion.Version23, Profile.Extended);
            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }).ToArray();
        Assert.AreEqual(texts[0], texts[1]);
    }
}
