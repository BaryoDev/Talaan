# Erste Schritte

[English](../en/getting-started.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Diese Seite zeigt, wie eine Rechnung erstellt, gespeichert, wieder eingelesen und geprüft wird.

## Installieren

```xml
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
<PackageReference Include="EveryInvoice.Rules.Germany" Version="0.1.0-preview.1" />
```

`EveryInvoice` liest und schreibt Rechnungen. `EveryInvoice.Rules.Germany` prüft sie und bringt `EveryInvoice.Validation`
mit. Wird nur eines von beiden gebraucht, genügt das jeweilige Paket. Sollen auch ZUGFeRD und Factur-X geprüft
werden, kommt `EveryInvoice.Rules.FacturX` hinzu, siehe [Rechnungen prüfen](checking-invoices.md).

`EveryInvoice` läuft unter .NET 8 oder neuer, .NET Framework 4.6.1 oder neuer und überall, wo .NET Standard 2.0
unterstützt wird. `EveryInvoice.Pdf` braucht auf der älteren Plattform .NET Framework 4.6.2. Die Prüfung läuft
unter .NET 8 oder neuer und überall, wo .NET Standard 2.0 unterstützt wird.

Die Pakete liegen noch nicht auf nuget.org. Sie lassen sich in dem Ordner bauen, in dem
`Directory.Build.props` liegt; danach wird `artifacts/packages` als Paketquelle eingetragen:

```bash
for project in src/*/*.csproj; do dotnet pack "$project" -c Release; done
dotnet nuget add source "$PWD/artifacts/packages" --name everyinvoice
```

## Eine Rechnung erstellen

Der Namensraum ist `s2industries.ZUGFeRD`, wie in ZUGFeRD-csharp.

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

Die Summen und die Aufschlüsselung der Umsatzsteuer berechnet das eigene Programm. Die Bibliothek schreibt,
was ihr übergeben wird. Summen, die nicht aufgehen, findet die Prüfung weiter unten.

## Speichern

Eine Rechnung kann in mehreren Formaten gespeichert werden.

<!-- snippet: save -->
```csharp
InvoiceDescriptor invoice = CreateInvoice();

// XRechnung, in one of its two XML formats
invoice.Save("xrechnung-ubl.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
invoice.Save("xrechnung-cii.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);

// ZUGFeRD / Factur-X, profile EN 16931 (called Comfort here)
invoice.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);
```

UBL und CII sind die beiden XML-Sprachen, die EN 16931 zulässt. XRechnung erlaubt beide. ZUGFeRD und
Factur-X verwenden CII.

Das Profil sollte immer angegeben werden. Ohne Angabe schreibt `Save` das ZUGFeRD-Profil Basic, wie es auch
ZUGFeRD-csharp tut.

## Eine Rechnung lesen

`Load` erkennt selbst, welches Format und welche Version eine Datei hat.

<!-- snippet: load -->
```csharp
InvoiceDescriptor loaded = InvoiceDescriptor.Load("xrechnung-ubl.xml");

Console.WriteLine($"{loaded.InvoiceNo} from {loaded.Seller.Name}: {loaded.DuePayableAmount} {loaded.Currency}");
foreach (TradeLineItem line in loaded.TradeLineItems)
    Console.WriteLine($"{line.BilledQuantity} x {line.Name}");
```

## Vor dem Versand prüfen

<!-- snippet: check-descriptor -->
```csharp
InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

using var xml = new MemoryStream();
invoice.Save(xml, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
xml.Position = 0;

CheckResult result = new InvoiceChecker(GermanRules.Current).Check(xml);
```

`result.IsValid` sagt, ob die Prüfung bestanden ist, und `result.Findings` nennt die Befunde. Mehr dazu unter
[Rechnungen prüfen](checking-invoices.md).

## Gutschrift und Rechnungskorrektur

Das Wort *Gutschrift* hat zwei Bedeutungen. Im Umsatzsteuerrecht ist eine Gutschrift eine Rechnung, die der
Leistungsempfänger ausstellt. Im kaufmännischen Alltag ist damit oft eine Erstattung gemeint. Maßgeblich ist,
was das Dokument bewirkt, nicht wie es im Alltag heißt.

| Dokument | `InvoiceType` | Code |
| --- | --- | --- |
| Rechnung | `Invoice` | 380 |
| Kaufmännische Gutschrift (*credit note*) | `CreditNote` | 381 |
| Rechnungskorrektur | `Correction` | 384 |
| Gutschrift im Sinne des Umsatzsteuerrechts (*self-billed invoice*) | `SelfBilledInvoice` | 389 |

Eine Rechnungskorrektur nennt die Rechnung, die sie berichtigt:

<!-- snippet: correct -->
```csharp
InvoiceDescriptor correction = CreateInvoice();
correction.InvoiceNo = "2027-0051";

// 384, a corrected invoice (Rechnungskorrektur). For a credit note use InvoiceType.CreditNote, code 381.
correction.Type = InvoiceType.Correction;
correction.AddInvoiceReferencedDocument("2027-0042", new DateTime(2027, 1, 15));

correction.Save("correction.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
```

## Auf der Kommandozeile

`EveryInvoice.Cli` ist ein .NET-Werkzeug.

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
