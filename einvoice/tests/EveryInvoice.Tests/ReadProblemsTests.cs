using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace s2industries.ZUGFeRD.Test;

/// <summary>Values that cannot be read, and invoices that are loaded and saved again.</summary>
[TestClass]
public class ReadProblemsTests
{
    private static string Save(InvoiceDescriptor invoice, Profile profile = Profile.XRechnung, ZUGFeRDFormats format = ZUGFeRDFormats.CII)
    {
        MemoryStream stream = new MemoryStream();
        invoice.Save(stream, ZUGFeRDVersion.Version23, profile, format);
        return Encoding.UTF8.GetString(stream.ToArray()).TrimStart('\uFEFF');
    }

    private static string Xml(string scenario, ZUGFeRDFormats format)
    {
        return Save(Compat.New.Scenarios.All().First(s => s.Key == scenario).Value(), Profile.XRechnung, format);
    }

    private static InvoiceDescriptor Load(string xml, bool strict = false)
    {
        return InvoiceDescriptor.Load(new MemoryStream(Encoding.UTF8.GetBytes(xml)), strict);
    }

    private static string Replace(string xml, string pattern, string replacement)
    {
        string result = new Regex(pattern).Replace(xml, replacement, 1);
        Assert.AreNotEqual(xml, result, pattern);
        return result;
    }

    private static string[] Values(string xml, string name)
    {
        return XDocument.Parse(xml).Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value).ToArray();
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDFormats.UBL)]
    public void AValidInvoiceHasNoProblems(ZUGFeRDFormats format)
    {
        Assert.AreEqual(0, Load(Xml("standard", format), strict: true).ReadProblems.Count);
        Assert.AreEqual(0, new InvoiceDescriptor().ReadProblems.Count);
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII, "HRK")]
    [DataRow(ZUGFeRDFormats.UBL, "XXY")]
    [DataRow(ZUGFeRDFormats.UBL, "EUR,USD")]
    [DataRow(ZUGFeRDFormats.UBL, "3")]
    public void AnUnknownCurrencyIsNotReplaced(ZUGFeRDFormats format, string code)
    {
        string xml = Replace(Xml("standard", format), "(<[a-z]+:(?:InvoiceCurrencyCode|DocumentCurrencyCode)>)EUR", "${1}" + code);

        InvoiceDescriptor invoice = Load(xml);

        Assert.AreEqual(CurrencyCodes.Unknown, invoice.Currency);
        ReadProblem problem = invoice.ReadProblems.Single();
        Assert.AreEqual(code, problem.RawText);
        StringAssert.EndsWith(problem.Path, "CurrencyCode");
        Assert.IsTrue(invoice.TaxTotalAmount.HasValue);

        UnsupportedException exception = Assert.ThrowsExactly<UnsupportedException>(() => Save(invoice, Profile.XRechnung, format));
        StringAssert.Contains(exception.Message, "CurrencyCodes");
        invoice.Currency = CurrencyCodes.EUR;
        Save(invoice, Profile.XRechnung, format);

        InvoiceReadException strict = Assert.ThrowsExactly<InvoiceReadException>(() => Load(xml, strict: true));
        StringAssert.Contains(strict.Message, code);
        Assert.AreEqual(1, strict.Problems.Count);
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDFormats.UBL)]
    public void AnUnknownInvoiceTypeIsNotReplaced(ZUGFeRDFormats format)
    {
        InvoiceDescriptor invoice = Load(Replace(Xml("standard", format), @">380</", ">ZZ9</"));
        Assert.AreEqual(InvoiceType.Unknown, invoice.Type);
        Assert.AreEqual("ZZ9", invoice.ReadProblems.Single().RawText);
        Assert.ThrowsExactly<UnsupportedException>(() => Save(invoice, Profile.XRechnung, format));
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDFormats.UBL)]
    public void AnUnknownTaxCategoryStaysEmpty(ZUGFeRDFormats format)
    {
        string xml = Xml("standard", format);
        xml = (format == ZUGFeRDFormats.CII) ? xml.Replace("CategoryCode>S<", "CategoryCode>Q9<") : Regex.Replace(xml, @"(Category>\s*<cbc:ID>)S<", "${1}Q9<");
        InvoiceDescriptor invoice = Load(xml);
        Assert.IsTrue(invoice.Taxes.All(t => t.CategoryCode == null));
        Assert.IsTrue(invoice.TradeLineItems.All(l => l.TaxCategoryCode == null));
        Assert.IsTrue(invoice.ReadProblems.Count > 0 && invoice.ReadProblems.All(p => p.RawText == "Q9"));
    }

    [TestMethod]
    [DataRow("1,50", null)]
    [DataRow("(12)", null)]
    [DataRow("1e3", null)]
    [DataRow("€ 5", null)]
    [DataRow("abc", null)]
    [DataRow(" -1.50\n", "-1.50")]
    [DataRow("+7", "7")]
    [DataRow(".5", "0.5")]
    public void OnlyPlainNumbersAreRead(string text, string? expected)
    {
        foreach (ZUGFeRDFormats format in new[] { ZUGFeRDFormats.CII, ZUGFeRDFormats.UBL })
        {
            InvoiceDescriptor invoice = Load(Replace(Xml("standard", format), "(<[a-z]+:(?:DuePayableAmount|PayableAmount)[^>]*>)[^<]*", "${1}" + text));
            Assert.AreEqual(expected == null ? null : Decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), invoice.DuePayableAmount);
            Assert.AreEqual(expected == null ? 1 : 0, invoice.ReadProblems.Count);
        }
    }

    [TestMethod]
    [DataRow("2026-01-31", true)]
    [DataRow("2026-01-31Z", true)]
    [DataRow("2026-01-31-05:00", true)]
    [DataRow("2026-01-31+01:00", true)]
    [DataRow("2026-01-31T10:20:30", true)]
    [DataRow("2026-01-31T10:20:30.5Z", true)]
    [DataRow("20260131", true)]
    [DataRow("2026-02-31", false)]
    [DataRow("31.01.2026", false)]
    [DataRow("2026-1-31", false)]
    public void Dates(string text, bool isDate)
    {
        InvoiceDescriptor invoice = Load(Replace(Xml("standard", ZUGFeRDFormats.UBL), "(<cbc:IssueDate>)[^<]*", "${1}" + text));
        Assert.AreEqual(isDate ? new DateTime(2026, 1, 31) : (DateTime?)null, invoice.InvoiceDate?.Date);
        Assert.AreEqual(isDate ? 0 : 1, invoice.ReadProblems.Count);
    }

    [TestMethod]
    public void AFailedSaveKeepsTheFile()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "old");
            InvoiceDescriptor invoice = Load(Xml("standard", ZUGFeRDFormats.UBL));
            invoice.Currency = CurrencyCodes.Unknown;
            foreach (ZUGFeRDFormats format in new[] { ZUGFeRDFormats.CII, ZUGFeRDFormats.UBL })
            {
                Assert.ThrowsExactly<UnsupportedException>(() => invoice.Save(file, ZUGFeRDVersion.Version23, Profile.XRechnung, format));
                Assert.AreEqual("old", File.ReadAllText(file));
            }

            invoice.Currency = CurrencyCodes.EUR;
            invoice.Save(file, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
            Assert.AreEqual(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL), File.ReadAllText(file).TrimStart('\uFEFF'));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void ADueDateAloneHasNoEmptyDescription()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        invoice.GetTradePaymentTerms().Clear();
        invoice.AddTradePaymentTerms("", new DateTime(2026, 2, 1));
        XElement terms = XDocument.Parse(Save(invoice)).Descendants().Single(e => e.Name.LocalName == "SpecifiedTradePaymentTerms");
        Assert.AreEqual("DueDateDateTime", terms.Elements().Single().Name.LocalName);
    }

    [TestMethod]
    [DataRow("VAT", TaxRegistrationSchemeID.VA, 0)]
    [DataRow("VA", TaxRegistrationSchemeID.VA, 0)]
    [DataRow("FC", TaxRegistrationSchemeID.FC, 0)]
    [DataRow("XX", TaxRegistrationSchemeID.Unknown, 1)]
    public void TheSchemeOfATaxNumberIsNotGuessed(string scheme, TaxRegistrationSchemeID expected, int problems)
    {
        string xml = new Regex("(<ram:SpecifiedTaxRegistration>\\s*<ram:ID schemeID=\")[^\"]*").Replace(Xml("standard", ZUGFeRDFormats.CII), "${1}" + scheme, 1);
        InvoiceDescriptor invoice = Load(xml);
        Assert.AreEqual(expected, invoice.SellerTaxRegistration[0].SchemeID);
        Assert.AreEqual(problems, invoice.ReadProblems.Count);
    }

    [TestMethod]
    public void AnInvoiceInsideOfAnotherElementIsRefused()
    {
        string xml = Regex.Replace(Xml("standard", ZUGFeRDFormats.UBL), @"^<\?xml[^>]*\?>", "");
        Assert.ThrowsExactly<UnsupportedException>(() => Load("<testSet>" + xml + "</testSet>"));
    }

    [TestMethod]
    [DataRow("380")]
    [DataRow("326")]
    [DataRow("381")]
    public void ACreditNoteStaysACreditNote(string code)
    {
        string xml = Xml("credit-note", ZUGFeRDFormats.UBL);
        Assert.AreEqual("CreditNote", XDocument.Parse(xml).Root!.Name.LocalName);
        InvoiceDescriptor invoice = Load(Regex.Replace(xml, @"(<cbc:CreditNoteTypeCode>)\d+", "${1}" + code));

        xml = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.AreEqual("CreditNote", XDocument.Parse(xml).Root!.Name.LocalName);
        CollectionAssert.AreEqual(new[] { code }, Values(xml, "CreditNoteTypeCode"));

        invoice.Type = InvoiceType.DebitNote; // a new type decides itself
        Assert.AreEqual("Invoice", XDocument.Parse(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL)).Root!.Name.LocalName);
    }

    [TestMethod]
    public void AllInvoiceTypesCanBeSavedAsUbl()
    {
        // BR-CL-01 of EN 16931
        int[] creditNotes = { 81, 83, 261, 262, 296, 308, 381, 396, 420, 458, 502, 503, 532 };
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        foreach (InvoiceType type in Enum.GetValues<InvoiceType>().Where(t => t != InvoiceType.Unknown))
        {
            invoice.Type = type;
            XElement root = XDocument.Parse(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL)).Root!;
            string code = root.Elements().Single(e => e.Name.LocalName.EndsWith("TypeCode")).Value;
            Assert.AreEqual(creditNotes.Contains(Int32.Parse(code)) ? "CreditNote" : "Invoice", root.Name.LocalName, code);
        }
    }

    [TestMethod]
    public void ThePaymentMeansTextIsWrittenOnce()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "two-accounts").Value();
        invoice.PaymentMeans.Information = "Transfer";
        for (int i = 0; i < 2; i++)
        {
            XDocument document = XDocument.Parse(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL));
            XElement[] codes = document.Descendants().Where(e => e.Name.LocalName == "PaymentMeansCode").ToArray();
            Assert.IsTrue(codes.Length > 1);
            Assert.AreEqual("Transfer", codes.Single(c => c.Attribute("name") != null).Attribute("name")!.Value);
        }
    }

    [TestMethod]
    public void AllCodesOfTheListsAreKnown()
    {
        string xml = Xml("standard", ZUGFeRDFormats.UBL);
        foreach (string code in new[] { "A9", "10", "MIK", "XBX" })
        {
            InvoiceDescriptor invoice = Load(Regex.Replace(xml, "unitCode=\"[^\"]*\"", $"unitCode=\"{code}\""), strict: true);
            StringAssert.Contains(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL), $"unitCode=\"{code}\"");
        }
    }

    [TestMethod]
    [DataRow(ZUGFeRDFormats.CII)]
    [DataRow(ZUGFeRDFormats.UBL)]
    public void AWithdrawnAddressSchemeIsKept(ZUGFeRDFormats format)
    {
        string xml = Regex.Replace(Xml("standard", format), "(<[a-z]+:(?:URIID|EndpointID) schemeID=)\"[^\"]*\"", "${1}\"9958\"");
        InvoiceDescriptor invoice = Load(xml);
        Assert.AreEqual(2, invoice.ReadProblems.Count(p => p.RawText == "9958"));
        Assert.AreEqual(2, Regex.Matches(Save(invoice, Profile.XRechnung, format), "schemeID=\"9958\"").Count);
    }

    [TestMethod]
    public void BasicHasOnePriceDiscountAtMost()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        TradeLineItem line = invoice.GetTradeLineItems().First();
        line.GrossUnitPrice = 12m;
        line.AddTradeAllowance(CurrencyCodes.EUR, 12m, 1m, "one");
        Assert.AreEqual(1, Values(Save(invoice, Profile.Basic), "AppliedTradeAllowanceCharge").Length);
        line.AddTradeAllowance(CurrencyCodes.EUR, 12m, 1m, "two");
        Assert.AreEqual(0, Values(Save(invoice, Profile.Basic), "GrossPriceProductTradePrice").Length);
        Assert.AreEqual(2, Values(Save(invoice, Profile.Extended), "AppliedTradeAllowanceCharge").Length);
    }

    [TestMethod]
    public void AnEmptyPaymentOfThirdPartiesIsNone()
    {
        string xml = Xml("standard", ZUGFeRDFormats.UBL);
        int position = xml.IndexOf("<cac:TaxTotal>", StringComparison.Ordinal);
        InvoiceDescriptor invoice = Load(xml.Insert(position, "<cac:PrepaidPayment></cac:PrepaidPayment>"));
        Assert.AreEqual(0, invoice.ThirdPartyPayments.Count);
    }

    /// <summary>As in ZUGFeRD-csharp 18.0.1: callers see such a code with Enum.IsDefined, ToString or a cast, and it is not lost.</summary>
    [TestMethod]
    public void AnUnknownNumericCodeKeepsItsNumber()
    {
        string xml = Xml("standard", ZUGFeRDFormats.CII);
        StringAssert.Contains(xml, "<ram:TypeCode>380</ram:TypeCode>");
        InvoiceDescriptor invoice = Load(xml.Replace("<ram:TypeCode>380</ram:TypeCode>", "<ram:TypeCode>9123</ram:TypeCode>").Replace("unitCode=\"H87\"", "unitCode=\"999\""));

        Assert.IsFalse(Enum.IsDefined(typeof(InvoiceType), invoice.Type));
        Assert.AreEqual(9123, (int)invoice.Type);
        Assert.AreEqual("9123", invoice.Type.ToString());
        Assert.IsTrue(invoice.ReadProblems.Any(p => p.RawText == "9123"));
        QuantityCodes unit = invoice.TradeLineItems.Select(l => l.UnitCode).First(u => u.HasValue && !Enum.IsDefined(typeof(QuantityCodes), u.Value)).Value;
        Assert.AreEqual("999", unit.ToString());

        string saved = Save(invoice);
        StringAssert.Contains(saved, "<ram:TypeCode>9123</ram:TypeCode>");
        StringAssert.Contains(saved, "unitCode=\"999\"");
        Assert.ThrowsExactly<NotImplementedException>(() => Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL));
    }

    /// <summary>The position of a member is no code: 7 was read as unit CEL, 0 as 3B, and 0321 became 321.</summary>
    [TestMethod]
    [DataRow("7")]
    [DataRow("0")]
    [DataRow("0321")]
    [DataRow("-5")]
    [DataRow("+5")]
    [DataRow("1.5")]
    public void ANumberThatIsNoCodeIsNoOtherCode(string code)
    {
        InvoiceDescriptor invoice = Load(Xml("standard", ZUGFeRDFormats.CII).Replace("unitCode=\"H87\"", "unitCode=\"" + code + "\""));
        Assert.IsTrue(invoice.TradeLineItems.Any(l => l.UnitCode == null));
        Assert.IsTrue(invoice.ReadProblems.Any(p => p.RawText == code));
    }

    /// <summary>A program that uses (QuantityCodes)999 for "unknown" must not get one of the new codes.</summary>
    [TestMethod]
    public void NewMembersDoNotTakeNumbersThatWereFree()
    {
        // enum, number of members in ZUGFeRD-csharp 18.0.1
        foreach ((Type type, int members) in new[]
                 {
                     (typeof(CurrencyCodes), 178), (typeof(DesignatedProductClassificationClassCodes), 185), (typeof(ElectronicAddressSchemeIdentifiers), 97),
                     (typeof(GlobalIDSchemeIdentifiers), 235), (typeof(InvoiceType), 61), (typeof(QuantityCodes), 167), (typeof(ReferenceTypeCodes), 38),
                     (typeof(SubjectCodes), 27), (typeof(TaxExemptionReasonCodes), 87)
                 })
        {
            int[] numbers = Enum.GetValues(type).Cast<object>().Select(Convert.ToInt32).ToArray();
            Assert.IsTrue(numbers.Length > members, type.Name);
            Assert.AreEqual(members, numbers.Count(n => n < 10000), type.Name);
            Assert.IsTrue(numbers.All(n => n <= short.MaxValue), type.Name);
        }
    }

    [TestMethod]
    public void AnXRechnungExtensionStaysOne()
    {
        const string extension = "#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0";
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        Assert.IsFalse(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL).Contains(extension));

        invoice.ThirdPartyPayments.Add(new ThirdPartyPayment() { Type = "Parking", Amount = 10m, Description = "Operator B" });
        string xml = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        StringAssert.EndsWith(Values(xml, "CustomizationID").Single(), extension);
        ThirdPartyPayment payment = Load(xml).ThirdPartyPayments.Single();
        Assert.AreEqual(("Parking", 10m, "Operator B"), (payment.Type, payment.Amount, payment.Description));

        // CII has no element for them, the identifier stays
        string cii = Xml("standard", ZUGFeRDFormats.CII).Replace("kosit:xrechnung_3.0<", "kosit:xrechnung_3.0" + extension + "<");
        InvoiceDescriptor loaded = Load(cii);
        Assert.AreEqual(Profile.XRechnung, loaded.Profile);
        StringAssert.Contains(Save(loaded), extension);
        Assert.IsFalse(Save(loaded, Profile.Comfort).Contains(extension));
    }

    [TestMethod]
    public void SubLinesWithoutQuantityKeepTheirLines()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        string xml = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        const string item = "<cac:Item><cbc:Name>x</cbc:Name><cac:ClassifiedTaxCategory><cbc:ID>S</cbc:ID><cbc:Percent>19</cbc:Percent><cac:TaxScheme><cbc:ID>VAT</cbc:ID></cac:TaxScheme></cac:ClassifiedTaxCategory></cac:Item>";
        const string leaf = "<cac:SubInvoiceLine><cbc:ID>1.1.1</cbc:ID><cbc:InvoicedQuantity unitCode=\"C62\">2</cbc:InvoicedQuantity><cbc:LineExtensionAmount currencyID=\"EUR\">4</cbc:LineExtensionAmount>" + item
            + "<cac:Price><cbc:PriceAmount currencyID=\"EUR\">2</cbc:PriceAmount></cac:Price></cac:SubInvoiceLine>";
        const string sum = "<cac:SubInvoiceLine><cbc:ID>1.1</cbc:ID><cbc:LineExtensionAmount currencyID=\"EUR\">4</cbc:LineExtensionAmount>" + item + leaf + leaf + "</cac:SubInvoiceLine>";
        xml = Save(Load(Replace(xml, "</cac:InvoiceLine>", sum + "</cac:InvoiceLine>")), Profile.XRechnung, ZUGFeRDFormats.UBL);

        XElement saved = XDocument.Parse(xml).Descendants().First(e => e.Name.LocalName == "SubInvoiceLine");
        CollectionAssert.AreEqual(new[] { "ID", "LineExtensionAmount", "Item", "SubInvoiceLine", "SubInvoiceLine" }, saved.Elements().Select(e => e.Name.LocalName).ToArray());
    }

    [TestMethod]
    public void NoLineIsLostIfItsParentIsMissing()
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        int lines = invoice.GetTradeLineItems().Count;
        TradeLineItem line = invoice.GetTradeLineItems().First();
        line.SetParentLineId("not there");
        string xml = Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL);
        Assert.AreEqual(lines, XDocument.Parse(xml).Descendants().Count(e => e.Name.LocalName == "InvoiceLine"));
        Assert.IsFalse(xml.Contains("extension:xrechnung"));

        line.SetParentLineId(line.AssociatedDocument.LineID);
        Assert.ThrowsExactly<UnsupportedException>(() => Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL));
    }

    [TestMethod]
    public void IdentifiersOfAUblFileAreKept()
    {
        string xml = Xml("standard", ZUGFeRDFormats.UBL);
        const string ids = "<cac:PartyIdentification><cbc:ID schemeID=\"0088\">4000001123452</cbc:ID></cac:PartyIdentification>";
        xml = Regex.Replace(xml, @"<cac:PartyIdentification>.*?</cac:PartyIdentification>\s*", "", RegexOptions.Singleline);
        xml = Replace(xml, @"(<cac:AccountingSupplierParty>\s*<cac:Party>\s*(?:<cbc:EndpointID.*?</cbc:EndpointID>)?)", "${1}" + ids);
        string saved = Save(Load(xml), Profile.XRechnung, ZUGFeRDFormats.UBL);
        StringAssert.Contains(saved, "<cbc:ID schemeID=\"0088\">4000001123452</cbc:ID>");
    }

    [TestMethod]
    [DataRow(Profile.Comfort)]
    [DataRow(Profile.BasicWL)]
    public void ACashDiscountIsTextWhereTheProfileHasNoElementsForIt(Profile profile)
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        invoice.GetTradePaymentTerms().Clear();
        invoice.AddTradePaymentTerms("30 days", new DateTime(2026, 2, 1));
        invoice.AddTradePaymentTerms(null, null, PaymentTermsType.Skonto, 14, 2m);
        XElement terms = XDocument.Parse(Save(invoice, profile)).Descendants().Single(e => e.Name.LocalName == "SpecifiedTradePaymentTerms");
        Assert.AreEqual("30 days\n#SKONTO#TAGE=14#PROZENT=2.00#", terms.Elements().First().Value);
        Assert.AreEqual(2, terms.Elements().Count());

        // loaded from the text of an XRechnung
        invoice.GetTradePaymentTerms().Clear();
        const string text = "Thank you\n#SKONTO#TAGE=7#PROZENT=3.00#\n#SKONTO#TAGE=14#PROZENT=2.00#";
        invoice.AddTradePaymentTerms(text);
        invoice = Load(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL));
        Assert.AreEqual(text, Values(Save(invoice, profile), "SpecifiedTradePaymentTerms").Single());
    }

    [TestMethod]
    [DataRow("#SKONTO#TAGE=14#PROZENT=2,00#")]
    [DataRow("#SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=1.234#")]
    [DataRow("#SKONTO#TAGE=14 #PROZENT=2.00#")]
    public void AnUnreadableCashDiscountStaysText(string terms)
    {
        InvoiceDescriptor invoice = Compat.New.Scenarios.All().First(s => s.Key == "standard").Value();
        invoice.GetTradePaymentTerms().Clear();
        invoice.AddTradePaymentTerms(terms);
        Assert.AreEqual(terms, Load(Save(invoice, Profile.XRechnung, ZUGFeRDFormats.UBL)).GetTradePaymentTerms().Single().Description);
    }
}
