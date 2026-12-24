// A small program as a user of ZUGFeRD-csharp would write it. It does not know EveryInvoice.
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

string folder = args[1];
Directory.CreateDirectory(folder);

InvoiceDescriptor invoice = InvoiceDescriptor.CreateInvoice("2026-17", new DateTime(2026, 1, 15), CurrencyCodes.EUR);
invoice.BusinessProcess = "urn:fdc:peppol.eu:2017:poacc:billing:01:1.0";
invoice.ReferenceOrderNo = "04011000-12345-34";
invoice.SetSeller("Beispiel GmbH", "80333", "München", "Lieferweg 20", CountryCodes.DE, id: "");
invoice.SetSellerContact("Erika Muster", emailAddress: "rechnung@example.com", phoneno: "+49 89 1234567");
invoice.SetSellerElectronicAddress("DE123456789", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
invoice.AddSellerTaxRegistration("DE123456789", TaxRegistrationSchemeID.VA);
invoice.SetBuyer("Kunde AG", "60311", "Frankfurt am Main", "Kundenstraße 15", CountryCodes.DE, id: "K-1");
invoice.SetBuyerElectronicAddress("DE987654321", ElectronicAddressSchemeIdentifiers.GermanyVatNumber);
invoice.ActualDeliveryDate = new DateTime(2026, 1, 12);
invoice.SetPaymentMeans(PaymentMeansTypeCodes.SEPACreditTransfer);
invoice.AddCreditorFinancialAccount("DE02120300000000202051", "BYLADEM1001");
invoice.AddTradePaymentTerms("Zahlbar innerhalb von 30 Tagen", new DateTime(2026, 2, 14));
invoice.AddTradeLineItem("Beratung", 80m, QuantityCodes.HUR, billedQuantity: 10m, lineTotalAmount: 800m,
                         taxType: TaxTypes.VAT, categoryCode: TaxCategoryCodes.S, taxPercent: 19m);
invoice.AddApplicableTradeTax(800m, 19m, 152m, TaxTypes.VAT, TaxCategoryCodes.S);
invoice.SetTotals(800m, taxBasisAmount: 800m, taxTotalAmount: 152m, grandTotalAmount: 952m, duePayableAmount: 952m);

invoice.Save(Path.Combine(folder, "cii.xml"), ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);
invoice.Save(Path.Combine(folder, "ubl.xml"), ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
await InvoicePdfProcessor.SaveToPdfAsync(Path.Combine(folder, "invoice.pdf"), ZUGFeRDVersion.Version23, Profile.Comfort, ZUGFeRDFormats.CII, args[0], invoice);

InvoiceDescriptor loaded = await InvoicePdfProcessor.LoadFromPdfAsync(Path.Combine(folder, "invoice.pdf"));
Console.WriteLine(loaded.InvoiceNo + " " + loaded.GrandTotalAmount + " from " + typeof(InvoiceDescriptor).Assembly.GetName().Name);
