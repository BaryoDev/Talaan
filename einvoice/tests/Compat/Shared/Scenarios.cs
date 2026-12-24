using s2industries.ZUGFeRD;

#if OLD
namespace Compat.Old;
#else
namespace Compat.New;
#endif

/// <summary>
/// Hand-written invoices that follow the rules of EN 16931 and XRechnung as far as the API allows.
/// Compiled twice, once against the released package and once against our port.
/// All names, numbers and addresses are invented.
/// </summary>
public static class Scenarios
{
    private static readonly DateTime Issue = new DateTime(2026, 1, 15);

    public static IEnumerable<KeyValuePair<string, Func<InvoiceDescriptor>>> All()
    {
        yield return Of("standard", Standard);
        yield return Of("allowances", Allowances);
        yield return Of("zero-rated", () => SingleRate(TaxCategoryCodes.Z, null, null, "zero-rated"));
        yield return Of("exempt", () => SingleRate(TaxCategoryCodes.E, TaxExemptionReasonCodes.VATEX_EU_132_1I, "Umsatzsteuerfrei nach § 4 Nr. 21 UStG", "exempt"));
        yield return Of("reverse-charge", () => SingleRate(TaxCategoryCodes.AE, TaxExemptionReasonCodes.VATEX_EU_AE, "Steuerschuldnerschaft des Leistungsempfängers", "reverse-charge"));
        yield return Of("intra-community", () => SingleRate(TaxCategoryCodes.K, TaxExemptionReasonCodes.VATEX_EU_IC, "Innergemeinschaftliche Lieferung", "intra-community"));
        yield return Of("export", () => SingleRate(TaxCategoryCodes.G, TaxExemptionReasonCodes.VATEX_EU_G, "Ausfuhrlieferung", "export"));
        yield return Of("outside-scope", () => SingleRate(TaxCategoryCodes.O, TaxExemptionReasonCodes.VATEX_EU_O, "Nicht steuerbar", "outside-scope"));
        yield return Of("outside-scope-allowance", OutsideScopeAllowance);
        yield return Of("canary-islands", CanaryIslands);
        yield return Of("credit-note", CreditNote);
        yield return Of("credit-note-full", CreditNoteFull);
        yield return Of("correction", Correction);
        yield return Of("self-billed", SelfBilled);
        yield return Of("partial-invoice", PartialInvoice);
        yield return Of("references", References);
        yield return Of("attachments", Attachments);
        yield return Of("all-parties", AllParties);
        yield return Of("direct-debit", DirectDebit);
        yield return Of("card", Card);
        yield return Of("two-accounts", TwoAccounts);
        yield return Of("cash-discount-terms", CashDiscountTerms);
        yield return Of("line-details", LineDetails);
        yield return Of("small-prices", SmallPrices);
        yield return Of("tax-currency", TaxCurrency);
        yield return Of("prepaid-rounding", PrepaidRounding);
        yield return Of("sub-lines", SubLines);
        yield return Of("comment-line", CommentLine);
        yield return Of("logistics-charge", LogisticsCharge);
        yield return Of("special-characters", SpecialCharacters);
        yield return Of("sparse", Sparse);
        yield return Of("everything", Everything);
        yield return Of("empty", () => InvoiceDescriptor.CreateInvoice("R-0", Issue, CurrencyCodes.EUR));
    }

    private static KeyValuePair<string, Func<InvoiceDescriptor>> Of(string name, Func<InvoiceDescriptor> build)
    {
        return new KeyValuePair<string, Func<InvoiceDescriptor>>(name, build);
    }

    /// <summary>Everything XRechnung asks for except lines, taxes and totals.</summary>
    private static InvoiceDescriptor Head(string no)
    {
        InvoiceDescriptor d = InvoiceDescriptor.CreateInvoice("R-2026-" + no, Issue, CurrencyCodes.EUR);
        d.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
        d.Name = "RECHNUNG";
        d.ReferenceOrderNo = "04011000-12345-34";
        d.SetSeller("Beispiel Papier GmbH", "80333", "München", "Lieferweg 20", CountryCodes.DE, id: "",
                    legalOrganization: new LegalOrganization(null, "HRB 12345", "Beispiel Papier"));
        d.SetSellerElectronicAddress("DE123456789", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
        d.SetSellerContact("Erika Muster", "Vertrieb", "vertrieb@example.com", "+49 89 1234567");
        d.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        d.SetBuyer("Beispiel Kunde AG", "60311", "Frankfurt am Main", "Kundenstraße 15", CountryCodes.DE, id: "K-4711");
        d.SetBuyerElectronicAddress("DE987654321", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
        d.ActualDeliveryDate = new DateTime(2026, 1, 12);
        d.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer, "Überweisung");
        d.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001", name: "Beispiel Papier GmbH");
        d.PaymentReference = "R-2026-" + no;
        d.AddTradePaymentTerms("Zahlbar innerhalb von 30 Tagen", new DateTime(2026, 2, 14));
        return d;
    }

    private static InvoiceDescriptor Standard()
    {
        InvoiceDescriptor d = Head("001");
        d.AddNote("Rechnung zur Bestellung vom 2. Januar 2026.");
        d.AddNote("Geschäftsführung: Erika Muster", SubjectCodes.REG);
        d.AddTradeLineItem("Trennblätter A4", 9.90m, QuantityCodes.H87, grossUnitPrice: 9.90m, billedQuantity: 20m, lineTotalAmount: 198m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m,
                           id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"), sellerAssignedID: "TB100A4");
        d.AddTradeLineItem("Joghurt Banane", 5.50m, QuantityCodes.H87, billedQuantity: 50m, lineTotalAmount: 275m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m, buyerAssignedID: "J-1");
        d.AddApplicableTradeTax(198m, 19m, 37.62m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.AddApplicableTradeTax(275m, 7m, 19.25m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(473m, 0m, 0m, 473m, 56.87m, 529.87m, 0m, 529.87m);
        return d;
    }

    /// <summary>One line of 10 x 10.00, everything at 19 %.</summary>
    private static InvoiceDescriptor Simple(string no)
    {
        InvoiceDescriptor d = Head(no);
        SimpleLine(d);
        SimpleTotals(d);
        return d;
    }

    private static TradeLineItem SimpleLine(InvoiceDescriptor d)
    {
        return d.AddTradeLineItem("Beratung", 10m, QuantityCodes.HUR, billedQuantity: 10m, lineTotalAmount: 100m,
                                  taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
    }

    private static void SimpleTotals(InvoiceDescriptor d)
    {
        d.AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(100m, null, null, 100m, 19m, 119m, null, 119m);
    }

    private static InvoiceDescriptor Allowances()
    {
        InvoiceDescriptor d = Head("002");
        TradeLineItem line = d.AddTradeLineItem("Drucker", 90m, QuantityCodes.H87, grossUnitPrice: 100m, billedQuantity: 2m, lineTotalAmount: 175m,
                                                taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        line.AddTradeAllowance(CurrencyCodes.EUR, 100m, 10m, 10m, "Listenrabatt", AllowanceReasonCodes.Discount);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 180m, 9m, 5m, "Mengenrabatt", AllowanceReasonCodes.Discount);
        line.AddSpecifiedTradeCharge(CurrencyCodes.EUR, null, 4m, "Verpackung", ChargeReasonCodes.Packing);
        d.AddTradeAllowance(175m, CurrencyCodes.EUR, 17.50m, 10m, "Treuerabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.Discount);
        d.AddTradeCharge(null, CurrencyCodes.EUR, 12.50m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.FreightService);
        d.AddApplicableTradeTax(170m, 19m, 32.30m, TaxTypes.VAT, TaxCategoryCodes.S, allowanceChargeBasisAmount: -5m, lineTotalBasisAmount: 175m);
        d.SetTotals(175m, 12.50m, 17.50m, 170m, 32.30m, 202.30m, 0m, 202.30m);
        return d;
    }

    private static InvoiceDescriptor SingleRate(TaxCategoryCodes category, TaxExemptionReasonCodes? code, string reason, string no)
    {
        InvoiceDescriptor d = Head(no);
        d.AddBuyerTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);
        if (category == TaxCategoryCodes.K || category == TaxCategoryCodes.G)
        {
            d.ShipTo = new Party { Name = "Beispiel Lager", Street = "Rue 1", Postcode = "75001", City = "Paris", Country = CountryCodes.FR };
        }
        if (category == TaxCategoryCodes.O)
        {
            // BR-O-02: no VAT identifiers.
            d.SellerTaxRegistration.Clear();
            d.BuyerTaxRegistration.Clear();
            d.Seller.ID = new GlobalID(null, "S-1");
        }
        TradeLineItem line = d.AddTradeLineItem("Leistung", 25m, QuantityCodes.H87, billedQuantity: 4m, lineTotalAmount: 100m,
                                                taxType: TaxTypes.VAT, categoryCode: category, taxPercent: 0m);
        line.TaxExemptionReason = reason;
        line.TaxExemptionReasonCode = code;
        d.AddApplicableTradeTax(100m, 0m, 0m, TaxTypes.VAT, category, exemptionReasonCode: code, exemptionReason: reason);
        d.SetTotals(100m, null, null, 100m, 0m, 100m, null, 100m);
        return d;
    }

    private static InvoiceDescriptor OutsideScopeAllowance()
    {
        InvoiceDescriptor d = SingleRate(TaxCategoryCodes.O, TaxExemptionReasonCodes.VATEX_EU_O, "Nicht steuerbar", "outside-scope-2");
        d.AddTradeAllowance(100m, CurrencyCodes.EUR, 10m, 10m, "Rabatt", TaxTypes.VAT, TaxCategoryCodes.O, 0m, AllowanceReasonCodes.Discount);
        d.AddTradeCharge(null, CurrencyCodes.EUR, 5m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.O, 0m, ChargeReasonCodes.FreightService);
        d.Taxes[0].BasisAmount = 95m;
        d.SetTotals(100m, 5m, 10m, 95m, 0m, 95m, null, 95m);
        return d;
    }

    private static InvoiceDescriptor CanaryIslands()
    {
        InvoiceDescriptor d = Head("igic");
        d.AddTradeLineItem("Servicio", 100m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 100m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.L, taxPercent: 7m);
        d.AddApplicableTradeTax(100m, 7m, 7m, TaxTypes.VAT, TaxCategoryCodes.L);
        d.SetTotals(100m, null, null, 100m, 7m, 107m, null, 107m);
        return d;
    }

    private static InvoiceDescriptor CreditNote()
    {
        InvoiceDescriptor d = Simple("003");
        d.Type = InvoiceType.CreditNote;
        d.AddInvoiceReferencedDocument("R-2025-900", new DateTime(2025, 12, 1));
        return d;
    }

    private static InvoiceDescriptor CreditNoteFull()
    {
        InvoiceDescriptor d = References();
        d.InvoiceNo = "R-2026-004";
        d.Type = InvoiceType.CreditNote;
        return d;
    }

    private static InvoiceDescriptor Correction()
    {
        InvoiceDescriptor d = Simple("005");
        d.Type = InvoiceType.Correction;
        d.AddInvoiceReferencedDocument("R-2025-900", new DateTime(2025, 12, 1), InvoiceType.Invoice);
        return d;
    }

    private static InvoiceDescriptor SelfBilled()
    {
        InvoiceDescriptor d = Simple("006");
        d.Type = InvoiceType.SelfBilledInvoice;
        return d;
    }

    private static InvoiceDescriptor PartialInvoice()
    {
        InvoiceDescriptor d = Simple("007");
        d.Type = InvoiceType.PartialInvoice;
        d.SetBillingPeriod(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));
        return d;
    }

    private static InvoiceDescriptor References()
    {
        InvoiceDescriptor d = Simple("008");
        d.OrderNo = "B-100";
        d.OrderDate = new DateTime(2026, 1, 2);
        d.SellerOrderReferencedDocument = new SellerOrderReferencedDocument { ID = "AB-200", IssueDateTime = new DateTime(2026, 1, 3) };
        d.SetContractReferencedDocument("V-300", new DateTime(2025, 6, 1));
        d.SetSpecifiedProcuringProject("P-400", "Umbau");
        d.SetDespatchAdviceReferencedDocument("LA-500", new DateTime(2026, 1, 12));
        d.SetReceivingAdviceReferencedDocument("WE-600", new DateTime(2026, 1, 13));
        d.SetDeliveryNoteReferenceDocument("LS-700", new DateTime(2026, 1, 12));
        d.AddInvoiceReferencedDocument("R-2025-900", new DateTime(2025, 12, 1), InvoiceType.Invoice);
        d.AddReceivableSpecifiedTradeAccountingAccount("KST-800", AccountingAccountTypeCodes.Financial);
        d.SellerReferenceNo = "SR-1";
        return d;
    }

    private static InvoiceDescriptor Attachments()
    {
        InvoiceDescriptor d = Simple("009");
        d.AddAdditionalReferencedDocument("ANH-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, new DateTime(2026, 1, 10),
                                          "Stundennachweis", attachmentBinaryObject: System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 sample"), filename: "stunden.pdf");
        d.AddAdditionalReferencedDocument("ANH-2", AdditionalReferencedDocumentTypeCode.ReferenceDocument, null,
                                          "Liste", attachmentBinaryObject: System.Text.Encoding.ASCII.GetBytes("a;b\n1;2\n"), filename: "liste.csv");
        d.AddAdditionalReferencedDocument("ANH-3", AdditionalReferencedDocumentTypeCode.ReferenceDocument, null,
                                          "Verweis", uriID: "https://example.com/doc/3");
        d.AddAdditionalReferencedDocument("OBJ-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, null, null, ReferenceTypeCodes.AAB);
        return d;
    }

    private static InvoiceDescriptor AllParties()
    {
        InvoiceDescriptor d = Simple("010");
        d.Seller.GlobalID = new GlobalID(GlobalIDSchemeIdentifiers.GLN, "4000001123452");
        d.Seller.Description = "Amtsgericht München, HRB 12345";
        d.Seller.Street2 = "Haus 2";
        d.Seller.AddressLine3 = "Tor 3";
        d.Seller.CountrySubdivisionName = "Bayern";
        d.Seller.ContactName = "Zentrale";
        d.AddSellerTaxRegistration("201/113/40209", TaxRegistrationSchemeID.FC);
        d.Buyer.SpecifiedLegalOrganization = new LegalOrganization(GlobalIDSchemeIdentifiers.GLN, "4000001987658", "Kunde Handel");
        d.Buyer.Street2 = "2. Stock";
        d.Buyer.AddressLine3 = "Zimmer 5";
        d.Buyer.CountrySubdivisionName = "Hessen";
        d.AddBuyerTaxRegistration("DE987654321", TaxRegistrationSchemeID.VA);
        d.SetBuyerContact("Max Muster", "Einkauf", "einkauf@example.com", "+49 69 7654321", "+49 69 7654322");
        d.SellerTaxRepresentative = new Party { Name = "Steuervertretung GmbH", Street = "Amtsweg 1", Postcode = "10115", City = "Berlin", Country = CountryCodes.DE };
        d.AddSellerTaxRepresentativeTaxRegistration("DE111111125", TaxRegistrationSchemeID.VA);
        d.Payee = new Party { ID = new GlobalID(null, "PAY-1"), Name = "Factoring AG", SpecifiedLegalOrganization = new LegalOrganization(null, "HRB 999", "") };
        d.ShipTo = new Party
        {
            ID = new GlobalID(null, "LAGER-1"), Name = "Kunde Lager", Street = "Lagerweg 1", Street2 = "Rampe 4", AddressLine3 = "Tor 9",
            Postcode = "60314", City = "Frankfurt am Main", Country = CountryCodes.DE, CountrySubdivisionName = "Hessen"
        };
        d.ShipToContact = new Contact { Name = "Lagerleitung", PhoneNo = "+49 69 1", EmailAddress = "lager@example.com" };
        d.UltimateShipTo = new Party { Name = "Filiale", Street = "Filialweg 2", Postcode = "60316", City = "Frankfurt am Main", Country = CountryCodes.DE };
        d.ShipFrom = new Party { Name = "Werk", Street = "Werkstraße 3", Postcode = "80335", City = "München", Country = CountryCodes.DE };
        d.Invoicee = new Party { Name = "Rechnungsempfang", Street = "Postweg 4", Postcode = "60311", City = "Frankfurt am Main", Country = CountryCodes.DE };
        d.Invoicer = new Party { Name = "Abrechnung GmbH", Street = "Amtsweg 5", Postcode = "80333", City = "München", Country = CountryCodes.DE };
        d.InvoicerContact = new Contact { Name = "Abrechnung", OrgUnit = "Buchhaltung" };
        return d;
    }

    /// <summary>One valid invoice with as many different values as possible.</summary>
    public static InvoiceDescriptor Everything()
    {
        InvoiceDescriptor d = AllParties();
        InvoiceDescriptor references = References();
        d.InvoiceNo = "R-2026-023";
        d.PaymentReference = "R-2026-023";
        d.AddNote("Rechnung zur Bestellung vom 2. Januar 2026.");
        d.AddNote("Geschäftsführung: Erika Muster", SubjectCodes.REG);
        d.OrderNo = references.OrderNo;
        d.OrderDate = references.OrderDate;
        d.SellerOrderReferencedDocument = references.SellerOrderReferencedDocument;
        d.SetContractReferencedDocument("V-300", new DateTime(2025, 6, 1));
        d.SetSpecifiedProcuringProject("P-400", "Umbau");
        d.SetDespatchAdviceReferencedDocument("LA-500", new DateTime(2026, 1, 12));
        d.SetReceivingAdviceReferencedDocument("WE-600", new DateTime(2026, 1, 13));
        d.SetDeliveryNoteReferenceDocument("LS-700", new DateTime(2026, 1, 12));
        d.AddInvoiceReferencedDocument("R-2025-900", new DateTime(2025, 12, 1), InvoiceType.Invoice);
        d.AddInvoiceReferencedDocument("R-2025-901", new DateTime(2025, 12, 2), InvoiceType.Invoice);
        d.AddReceivableSpecifiedTradeAccountingAccount("KST-800", AccountingAccountTypeCodes.Financial);
        d.SellerReferenceNo = "SR-1";
        d.SetBillingPeriod(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31));
        d.AddAdditionalReferencedDocument("ANH-1", AdditionalReferencedDocumentTypeCode.ReferenceDocument, new DateTime(2026, 1, 10),
                                          "Stundennachweis", attachmentBinaryObject: System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 sample"), filename: "stunden.pdf");
        d.AddAdditionalReferencedDocument("ANH-3", AdditionalReferencedDocumentTypeCode.ReferenceDocument, null, "Verweis", uriID: "https://example.com/doc/3");
        d.AddAdditionalReferencedDocument("OBJ-1", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, null, null, ReferenceTypeCodes.AAB);
        d.SetTaxTotalInAccountingCurrency(21.05m, CurrencyCodes.CHF);
        d.AddTradePaymentTerms("", null, PaymentTermsType.Skonto, 14, 2.25m, 123.70m);

        d.TradeLineItems.Clear();
        d.Taxes.Clear();
        TradeLineItem line = LineDetails().TradeLineItems[0];
        d.TradeLineItems.Add(line);
        line.AddSpecifiedTradeAllowance(CurrencyCodes.EUR, 120m, 12m, 10m, "Mengenrabatt", AllowanceReasonCodes.Discount);
        line.AddSpecifiedTradeCharge(CurrencyCodes.EUR, null, 4m, "Verpackung", ChargeReasonCodes.Packing);
        line.LineTotalAmount = 112m;
        d.AddTradeLineItem("2", "Joghurt Banane", 5m, QuantityCodes.H87, billedQuantity: 10m, lineTotalAmount: 50m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 7m);
        d.AddTradeAllowance(162m, CurrencyCodes.EUR, 16.20m, 10m, "Treuerabatt", TaxTypes.VAT, TaxCategoryCodes.S, 19m, AllowanceReasonCodes.Discount);
        d.AddTradeCharge(null, CurrencyCodes.EUR, 5.20m, "Fracht", TaxTypes.VAT, TaxCategoryCodes.S, 19m, ChargeReasonCodes.FreightService);
        d.AddApplicableTradeTax(101m, 19m, 19.19m, TaxTypes.VAT, TaxCategoryCodes.S, allowanceChargeBasisAmount: -11m, lineTotalBasisAmount: 112m);
        d.AddApplicableTradeTax(50m, 7m, 3.50m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(162m, 5.20m, 16.20m, 151m, 22.69m, 173.69m, 50m, 123.70m, 0.01m);
        AdvancePayment advance = d.AddAdvancePayment(50m, new DateTime(2026, 1, 5));
        advance.AddIncludedTradeTax(new Tax { TaxAmount = 7.98m, Percent = 19m, TypeCode = TaxTypes.VAT, CategoryCode = TaxCategoryCodes.S });
        return d;
    }

    private static InvoiceDescriptor DirectDebit()
    {
        InvoiceDescriptor d = Simple("011");
        d.CreditorBankAccounts.Clear();
        d.SetPaymentMeansSepaDirectDebit("DE98ZZZ09999999999", "MANDAT-1", "Lastschrift");
        d.AddDebitorFinancialAccount("DE21860000000086001055", "GENODEF1XXX");
        return d;
    }

    private static InvoiceDescriptor Card()
    {
        InvoiceDescriptor d = Simple("012");
        d.CreditorBankAccounts.Clear();
        d.SetPaymentMeansBankCard("1234", "Max Muster", "Kartenzahlung");
        return d;
    }

    private static InvoiceDescriptor TwoAccounts()
    {
        InvoiceDescriptor d = Simple("013");
        d.AddCreditorFinancialAccount("DE88200800000970375700", "COBADEFFXXX", bankName: "Zweitbank", name: "Beispiel Papier GmbH");
        return d;
    }

    private static InvoiceDescriptor CashDiscountTerms()
    {
        InvoiceDescriptor d = Simple("014");
        d.ClearTradePaymentTerms();
        d.AddTradePaymentTerms("", new DateTime(2026, 2, 14), PaymentTermsType.Skonto, 14, 2.25m);
        d.AddTradePaymentTerms("", null, PaymentTermsType.Skonto, 28, 1m, 119m);
        d.AddTradePaymentTerms("", null, PaymentTermsType.Verzug, 30, 5m);
        return d;
    }

    private static InvoiceDescriptor LineDetails()
    {
        InvoiceDescriptor d = Head("015");
        TradeLineItem line = d.AddTradeLineItem("POS-1", "Schrauben M4", 12m, QuantityCodes.H87, "Edelstahl, 100 Stück je Packung",
                                                unitQuantity: 100m, grossUnitPrice: 15m, billedQuantity: 1000m, lineTotalAmount: 120m,
                                                taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m, comment: "Teillieferung",
                                                id: new GlobalID(GlobalIDSchemeIdentifiers.EAN, "4012345001235"), sellerAssignedID: "S-M4", buyerAssignedID: "K-M4",
                                                buyerOrderLineID: "10", buyerOrderID: "B-100", buyerOrderDate: new DateTime(2026, 1, 2),
                                                billingPeriodStart: new DateTime(2026, 1, 1), billingPeriodEnd: new DateTime(2026, 1, 31));
        line.AddTradeAllowance(CurrencyCodes.EUR, 15m, 3m, "Rabatt");
        line.AddApplicableProductCharacteristic("Material", "A2");
        line.AddApplicableProductCharacteristic("Gewinde", "M4");
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, "2022", "73181500", "Schrauben");
        line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.TSP, null, "44000000");
        line.OriginTradeCountry = CountryCodes.DE;
        line.IndustryAssignedID = "I-1";
        line.ModelID = "MOD-1";
        line.BatchID = "CH-1";
        line.BrandName = "Marke";
        line.ModelName = "Modell";
        line.SetPackageQuantity(10m, QuantityCodes.H87);
        line.SetChargeFreeQuantity(5m, QuantityCodes.H87);
        line.ActualDeliveryDate = new DateTime(2026, 1, 12);
        line.AddAdditionalReferencedDocument("OBJ-9", AdditionalReferencedDocumentTypeCode.InvoiceDataSheet, null, null, ReferenceTypeCodes.AAB);
        line.SetDeliveryNoteReferencedDocument("LS-700", new DateTime(2026, 1, 12), "1");
        line.SetContractReferencedDocument("V-300", new DateTime(2025, 6, 1), "2");
        line.AddReceivableSpecifiedTradeAccountingAccount("KST-1", AccountingAccountTypeCodes.Financial);
        line.AddIncludedReferencedProduct("Schraube einzeln", 100m, QuantityCodes.H87);
        line.ShipTo = new Party { Name = "Baustelle", Street = "Bauweg 1", Postcode = "60314", City = "Frankfurt am Main", Country = CountryCodes.DE };
        d.AddApplicableTradeTax(120m, 19m, 22.80m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(120m, null, null, 120m, 22.80m, 142.80m, null, 142.80m);
        return d;
    }

    private static InvoiceDescriptor SmallPrices()
    {
        InvoiceDescriptor d = Head("016");
        d.AddTradeLineItem("Strom", 0.123456m, QuantityCodes.KWH, billedQuantity: 1234.5678m, lineTotalAmount: 152.41m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        d.AddTradeLineItem("Etiketten", 1.5m, QuantityCodes.H87, unitQuantity: 0.125m, billedQuantity: 1m, lineTotalAmount: 12m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        d.AddApplicableTradeTax(164.41m, 19m, 31.24m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(164.41m, null, null, 164.41m, 31.24m, 195.65m, null, 195.65m);
        return d;
    }

    private static InvoiceDescriptor TaxCurrency()
    {
        InvoiceDescriptor d = Simple("017");
        d.Currency = CurrencyCodes.USD;
        d.SetTaxTotalInAccountingCurrency(17.40m, CurrencyCodes.EUR);
        return d;
    }

    private static InvoiceDescriptor PrepaidRounding()
    {
        InvoiceDescriptor d = Head("018");
        d.AddTradeLineItem("Ware", 99.99m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 99.99m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        d.AddApplicableTradeTax(99.99m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(99.99m, null, null, 99.99m, 19m, 118.99m, 50m, 69m, 0.01m);
        AdvancePayment advance = d.AddAdvancePayment(50m, new DateTime(2026, 1, 5));
        advance.AddIncludedTradeTax(new Tax { TaxAmount = 7.98m, Percent = 19m });
        return d;
    }

    private static InvoiceDescriptor SubLines()
    {
        InvoiceDescriptor d = Head("019");
        d.AddTradeLineItem("1", "Paket", 100m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 100m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m)
         .SetLineStatus(LineStatusCodes.NoAction, LineStatusReasonCodes.GROUP);
        d.AddTradeLineItem("1.1", "Teil A", 60m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 60m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m)
         .SetParentLineId("1").SetLineStatus(LineStatusCodes.NoAction, LineStatusReasonCodes.DETAIL);
        d.AddTradeLineItem("1.2", "Teil B", 40m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 40m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m)
         .SetParentLineId("1").SetLineStatus(LineStatusCodes.NoAction, LineStatusReasonCodes.GROUP);
        d.AddTradeLineItem("1.2.1", "Teil B1", 40m, QuantityCodes.H87, billedQuantity: 1m, lineTotalAmount: 40m,
                           taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m)
         .SetParentLineId("1.2").SetLineStatus(LineStatusCodes.NoAction, LineStatusReasonCodes.DETAIL);
        SimpleTotals(d);
        return d;
    }

    private static InvoiceDescriptor CommentLine()
    {
        InvoiceDescriptor d = Simple("020");
        d.AddTradeLineCommentItem("Vielen Dank für Ihren Auftrag.");
        d.AddTradeLineCommentItem("99", "Hinweis zur Lieferung", "Hinweis", "H-1");
        return d;
    }

    private static InvoiceDescriptor LogisticsCharge()
    {
        InvoiceDescriptor d = Head("021");
        SimpleLine(d);
        d.AddLogisticsServiceCharge(5.80m, "Versandkosten", TaxTypes.VAT, TaxCategoryCodes.S, 19m);
        d.AddApplicableTradeTax(105.80m, 19m, 20.10m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(100m, 5.80m, 0m, 105.80m, 20.10m, 125.90m, 0m, 125.90m);
        return d;
    }

    private static InvoiceDescriptor SpecialCharacters()
    {
        InvoiceDescriptor d = Simple("022");
        d.AddNote("<Hinweis> & \"Zitat\" 'x' ]]> \u20ac \U0001F4C4\r\nZeile 2\tTab");
        d.Seller.Name = "Müller & Söhne <GmbH>";
        d.TradeLineItems[0].Name = " Name mit Rand ";
        d.TradeLineItems[0].Description = "Zeile 1\nZeile 2\r\nZeile 3";
        return d;
    }

    /// <summary>Only what a caller must set, many optional values left at null.</summary>
    private static InvoiceDescriptor Sparse()
    {
        InvoiceDescriptor d = InvoiceDescriptor.CreateInvoice("R-1", Issue, CurrencyCodes.EUR);
        d.SetSeller("Verkäufer", null, null, null, CountryCodes.DE);
        d.SetBuyer("Käufer", null, null, null, CountryCodes.DE);
        d.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
        d.AddTradeLineItem("Ware", 1m, QuantityCodes.H87, billedQuantity: 1m, taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
        d.AddApplicableTradeTax(1m, 19m, 0.19m, TaxTypes.VAT, TaxCategoryCodes.S);
        d.SetTotals(1m, taxBasisAmount: 1m, taxTotalAmount: 0.19m, grandTotalAmount: 1.19m, duePayableAmount: 1.19m);
        return d;
    }
}
