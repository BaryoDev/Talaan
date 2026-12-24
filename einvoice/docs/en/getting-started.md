# Getting started

[Deutsch](../de/getting-started.md) | [All guides](../../README.md#guides)

This page creates an invoice, saves it, reads it back and checks it.

## Install

```xml
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
<PackageReference Include="EveryInvoice.Rules.Germany" Version="0.1.0-preview.1" />
```

`EveryInvoice` reads and writes invoices. `EveryInvoice.Rules.Germany` checks them and brings `EveryInvoice.Validation` with
it. If you only need one of the two, install only that one. To check ZUGFeRD or Factur-X as well, add
`EveryInvoice.Rules.FacturX`, see [Checking invoices](checking-invoices.md).

`EveryInvoice` runs on .NET 8 or later, .NET Framework 4.6.1 or later, and everything that supports
.NET Standard 2.0. `EveryInvoice.Pdf` needs .NET Framework 4.6.2 on the older platform. The checker runs on
.NET 8 or later and everything that supports .NET Standard 2.0.

The packages are not on nuget.org yet. Build them in the folder that holds
`Directory.Build.props`, and add `artifacts/packages` as a package source:

```bash
for project in src/*/*.csproj; do dotnet pack "$project" -c Release; done
dotnet nuget add source "$PWD/artifacts/packages" --name everyinvoice
```

## Create an invoice

The namespace is `s2industries.ZUGFeRD`, as in ZUGFeRD-csharp.

<!-- snippet: create -->
```csharp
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
```

You calculate the totals and the VAT breakdown yourself. The library writes what you give it. The check
below finds sums that do not add up.

## Save it

One invoice object can be saved in several formats.

<!-- snippet: save -->
```csharp
InvoiceDescriptor invoice = CreateInvoice();

// XRechnung, in one of its two XML formats
invoice.Save("xrechnung-ubl.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
invoice.Save("xrechnung-cii.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);

// ZUGFeRD / Factur-X, profile EN 16931 (called Comfort here)
invoice.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);
```

UBL and CII are the two XML languages that EN 16931 allows. XRechnung accepts both. ZUGFeRD and Factur-X
use CII.

Always pass the profile. Without it, `Save` writes the ZUGFeRD profile Basic, as ZUGFeRD-csharp does.

## Read an invoice

`Load` finds out by itself which format and version a file has.

<!-- snippet: load -->
```csharp
InvoiceDescriptor loaded = InvoiceDescriptor.Load("xrechnung-ubl.xml");

Console.WriteLine($"{loaded.InvoiceNo} from {loaded.Seller.Name}: {loaded.DuePayableAmount} {loaded.Currency}");
foreach (TradeLineItem line in loaded.TradeLineItems)
    Console.WriteLine($"{line.BilledQuantity} x {line.Name}");
```

## Check it before you send it

<!-- snippet: check-descriptor -->
```csharp
InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

using var xml = new MemoryStream();
invoice.Save(xml, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
xml.Position = 0;

CheckResult result = new InvoiceChecker(GermanRules.Current).Check(xml);
```

`result.IsValid` says whether it passed, and `result.Findings` lists what was found. See
[Checking invoices](checking-invoices.md).

## Credit notes and corrected invoices

These are two kinds of document with their own type codes. German law uses the word *Gutschrift* for an
invoice that the customer writes, so choose the type by what the document does, not by its everyday name.

| Document | `InvoiceType` | Code |
| --- | --- | --- |
| Invoice | `Invoice` | 380 |
| Credit note (in German commercial usage: *kaufmännische Gutschrift*) | `CreditNote` | 381 |
| Corrected invoice (*Rechnungskorrektur*) | `Correction` | 384 |
| Self-billed invoice (*Gutschrift* in the sense of VAT law) | `SelfBilledInvoice` | 389 |

A corrected invoice names the invoice it corrects:

<!-- snippet: correct -->
```csharp
InvoiceDescriptor correction = CreateInvoice();
correction.InvoiceNo = "2027-0051";

// 384, a corrected invoice (Rechnungskorrektur). For a credit note use InvoiceType.CreditNote, code 381.
correction.Type = InvoiceType.Correction;
correction.AddInvoiceReferencedDocument("2027-0042", new DateTime(2027, 1, 15));

correction.Save("correction.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
```

## On the command line

`EveryInvoice.Cli` is a .NET tool.

```bash
dotnet tool install --global EveryInvoice.Cli --version 0.1.0-preview.1
```

<!-- snippet: cli/validate -->
```console
$ everyinvoice validate invoice.xml
invoice.xml
  PASSED the rules listed below
  Kind of document: EN16931 XRechnung (UBL Invoice)
  Rules run: XML Schema UBL Invoice 2.1; EN 16931 rules (UBL) 1.3.16; XRechnung rules (UBL) 2.6.0
```
