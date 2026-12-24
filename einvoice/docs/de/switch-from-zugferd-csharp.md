# Umstieg von ZUGFeRD-csharp

[English](../en/switch-from-zugferd-csharp.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

`EveryInvoice` ersetzt `ZUGFeRD-csharp` 18.0.1, und `EveryInvoice.Pdf` ersetzt `ZUGFeRD.PDF-csharp` 18.0.1. Alle
öffentlichen Typen, Member, Standardwerte und Enum-Zahlen sind gleich. Ein Test vergleicht sie für jedes
Zielframework mit den veröffentlichten Paketen. In den meisten Projekten ändert sich eine Zeile.

## Den Paketverweis ändern

```xml
<!-- vorher -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- nachher -->
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
```

Danach neu bauen. Der Code bleibt, wie er ist, auch `using s2industries.ZUGFeRD;`. Wird die Änderung
zurückgenommen, ist der alte Stand wieder da.

Für Version 16 oder 17 gilt zusätzlich [Von Version 16 oder 17](#von-version-16-oder-17).

## PDF-Paket

```xml
<!-- vorher -->
<PackageReference Include="ZUGFeRD.PDF-csharp" Version="18.0.1" />
<!-- nachher -->
<PackageReference Include="EveryInvoice.Pdf" Version="0.1.0-preview.1" />
```

`EveryInvoice.Pdf` bringt `EveryInvoice` mit. Nennt das Projekt beide alten Pakete, werden beide Zeilen geändert. Das alte
und das neue Paket zusammen lassen sich nicht übersetzen, weil sie dieselben Typnamen enthalten (Fehler CS0433
oder CS0121).

## Zentrale Paketverwaltung

Mit einer `Directory.Packages.props` steht die Version dort, und die Projektdatei enthält nur den Namen. Beides
wird geändert.

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="EveryInvoice" Version="0.1.0-preview.1" />
```

```xml
<!-- die Projektdatei -->
<PackageReference Include="EveryInvoice" />
```

## Von Version 16 oder 17

`EveryInvoice` hat die öffentlichen Member von 18.0.0 und 18.0.1. Viele Änderungen in 17.x und 18 brechen alten Code, auch
bei `ZUGFeRD-csharp` selbst. Wir haben für jeden öffentlichen Member von 16.0.0 bis 17.5.0 einen Aufruf gegen `EveryInvoice`
übersetzt. Der Umstieg ist direkt möglich.

Diese alten Member funktionieren wieder. Der Compiler warnt und nennt den neuen Namen:

- `AddTradeAllowanceCharge`, `AddSpecifiedTradeAllowanceCharge`, `GetTradeAllowanceCharges`,
  `GetSpecifiedTradeAllowanceCharges`
- `AddTradeLineItem` mit der Einheit vor dem Preis (17.3 bis 17.5). Ohne Preis gibt es eine `ArgumentNullException`.
- `TradeLineItem.UnitQuantity`, `SetOrderReferencedDocument` mit zwei Werten, `SetTotals` mit `decimal?` als erstem Wert,
  `InvoiceValidator.Validate` und `ValidateAndPrint` ohne Version

Den Rest meldet der Compiler. Ein zweiter Name wäre dort mehrdeutig oder ließe eine unvollständige Rechnung zu:

| Bis | Vorher | Jetzt |
| --- | --- | --- |
| 17.2 | `SubjectCodes.Unknown`, `QuantityCodes.Unknown` usw. | `null`. Nur `CurrencyCodes` und `InvoiceType` haben `Unknown` |
| 17.2 | `CountryCodes c = party.Country;` und andere Codes, die jetzt `null` sein können | `CountryCodes? c = party.Country;` |
| 17.5 | `line.NetUnitPrice = price;` mit einem `decimal?` | `line.NetUnitPrice = price.Value;` |
| 17.2 | `AddTradeLineItem("Holz", "rund", QuantityCodes.MTR, 1, null, 9.9m, 2)` nach Position, oder ohne Einheit oder Preis | `AddTradeLineItem("Holz", 9.9m, QuantityCodes.MTR, "rund", 1, billedQuantity: 2)` |
| 17.2 | `AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT)` ohne Kategorie oder mit einem `TaxCategoryCodes?` | `AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S)` |
| 16.1 | `AddApplicableTradeTax(100m, 19m, TaxTypes.VAT)` ohne Steuerbetrag | wie darüber, mit dem Steuerbetrag als drittem Wert |
| 17.4 | `AddTradeCharge(...)` mit einem `TaxCategoryCodes?` | einen Wert übergeben, nicht `null` |
| 17.2 | Typ `TradeAllowanceCharge` | `AbstractTradeAllowanceCharge` oder `TradeAllowance` und `TradeCharge` |
| 17.4 | `line.AddTradeAllowance(..., chargePercentage: 5m, ...)` | `allowancePercentage: 5m` |
| 16.1 | `line.AddAdditionalReferencedDocument("4711", ReferenceTypeCodes.IV, date)` | `line.AddAdditionalReferencedDocument("4711", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.IV, date)` |
| 16.1 | `invoice.ReceivableSpecifiedTradeAccountingAccounts` | `invoice.GetReceivableSpecifiedTradeAccountingAccounts()` |
| 17.0 | `country.EnumToString()`, `country.FromString("DE")` | `country.ToString()`, `Enum.TryParse("DE", out CountryCodes country)`; nur `1A` ist `CountryCodes._1A` |
| 17.0 | `scheme.EnumToString()` von `GlobalIDSchemeIdentifiers` | das Attribut `EnumStringValue` des Members |
| 17.4 | `PaymentMeansTypeCodes.CreditTransfer`, `DebitTransfer`, `NotDefined`, `AutomatedClearingHouseCredit`, `AutomatedClearingHouseDebit`, `ACH...` | `CreditTransferNonSEPA`, `DebitTransferNonSEPA`, `InstrumentNotDefined`, `AchCredit`, `AchDebit`, `Ach...` |
| 17.4 | `ElectronicAddressSchemeIdentifiers.EM`, `LeitwegID`, `GermanLeitwegID`, `AS`, `AU`, `AN`, `AQ` | `ElectronicMailSmtp`, `LeitwegId`, `LeitwegId` (0204 statt 9958), `As2Exchange`, `FileTransferProtocol`, `OdetteFileTransferProtocol`, `X400AddressForMailText` |
| 17.2 | `AllowanceReasonCodes` mit Namen wie `VolumeDiscount` | die Namen der amtlichen Liste UNTDID 5189. Einige alte Namen standen für einen anderen Code: `VolumeDiscount` war 100, Sonderrabatt |
| 17.2 | `InvoiceType.Cancellation`, `GlobalIDSchemeIdentifiers.ODETTE` | `ReversalOfDebit` (457), `Odette` |
| 16.1 | `QuantityCodes.HAR`, `KTM`, `D64`; `InvoiceType.CorrectionOld` | `H18`, `KMT`, `XOK`; `Correction` (384) |
| 17.5 | `TaxExemptionReasonCodes.VATEX_132_2`; zurückgezogene Währungen wie `CurrencyCodes.DEM` oder `HRK` | entfernt, sie stehen in keiner aktuellen Liste |

Weitere Member mit langen Namen heißen ebenfalls anders. Der Code steht im Attribut `EnumStringValue` des neuen Members.

Zwei Änderungen sieht der Compiler nicht:

- `Save(file)` ohne Version schrieb bis 17.3 ZUGFeRD 1.0. Seit 17.4 ist es ZUGFeRD 2.3. Die Version sollte immer angegeben
  werden.
- Bis 17.2 war `(int)InvoiceType.Invoice` 380. Seit 17.3 ist die Zahl eines Members nicht mehr sein Code, und auch die
  Zahlen anderer Enums haben sich zwischen den Versionen geändert. Stehen solche Zahlen in einer Datenbank, werden sie zuerst
  mit der alten Version umgerechnet. Gespeichert wird am besten der Code oder der Name.

## Ein anderes Paket braucht ZUGFeRD-csharp noch

Dieser Befehl zeigt, wer das alte Paket mitbringt:

```bash
dotnet nuget why YourProject.csproj ZUGFeRD-csharp
```

Ist es ein eigenes Projekt, wird auch dieses umgestellt. Ist es ein fremdes Paket, braucht dessen übersetzter
Code zur Laufzeit die alte Assembly. Beide können nebeneinander geladen sein, der eigene Code darf aber nur eine
davon sehen. Das alte Paket wird deshalb vor dem Compiler verborgen und bleibt zur Laufzeit erhalten:

```xml
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" ExcludeAssets="compile" />
```

Die beiden Klassen `InvoiceDescriptor` sind dann verschiedene Typen. Ein Objekt kann nicht an das fremde Paket
übergeben oder von dort übernommen werden. Stattdessen wird das XML übergeben.

## Starke Namen

Beide Bibliotheken sind signiert, aber nicht mit dem Schlüssel des Originals, den nur dessen Inhaber hat.

| Assembly | Token des öffentlichen Schlüssels |
| --- | --- |
| `s2industries.ZUGFeRD` (alt) | `eae19aa9fbd2251d` |
| `s2industries.ZUGFeRD.PDF` (alt) | `18b03107da61b096` |
| `EveryInvoice`, `EveryInvoice.Pdf` | `3ebf8c20c92a9a01` |

- Programme, die gegen die alte Assembly übersetzt wurden, müssen neu übersetzt werden. Eine Bindungsumleitung
  hilft nicht, weil sie den Namen einer Assembly nicht ändern kann.
- Bindungsumleitungen für `s2industries.ZUGFeRD` in `app.config` oder `web.config` sind zu entfernen.
- `EveryInvoice.Validation` und die Regelpakete sind nicht signiert. Ein signiertes Programm unter .NET Framework
  kann sie nicht laden. Unter .NET 8 oder neuer spielt das keine Rolle.

## Assembly-Namen in Zeichenketten und Skripten

Der Namensraum ist gleich, die Datei heißt aber `EveryInvoice.dll` statt `s2industries.ZUGFeRD.dll`. Namen in
Zeichenketten sieht der Compiler nicht. Eine Suche nach `s2industries.ZUGFeRD` lohnt sich hier:

- `Type.GetType("s2industries.ZUGFeRD.InvoiceDescriptor, s2industries.ZUGFeRD")` und `Assembly.Load`. Der Teil
  nach dem Komma wird zu `EveryInvoice`.
- Einstellungen von Serialisierern und Dependency-Injection-Containern, die Typnamen speichern.
- Daten, die mit Typnamen gespeichert wurden, zum Beispiel JSON mit `$type`.
- PowerShell-Skripte mit `Add-Type -Path`, Installationsprogramme und Listen der auszuliefernden Dateien.
- `clr-namespace:s2industries.ZUGFeRD;assembly=s2industries.ZUGFeRD` in XAML.

## Projekte mit packages.config

Hier wird im NuGet-Fenster von Visual Studio das alte Paket deinstalliert und das neue installiert, damit sich
auch der Verweis in der Projektdatei ändert.

## Was an der Ausgabe anders ist

EveryInvoice schreibt dasselbe XML wie 18.0.1. Ausnahmen gibt es dort, wo 18.0.1 Dateien schrieb, die die amtlichen
Schemata oder Regeln ablehnen, oder Werte las, die nicht in der Datei stehen. Jede Änderung ist mit ihrem Grund
unter [Differences from ZUGFeRD-csharp](../differences-from-zugferd-csharp.md) aufgeführt (englisch). Ein Test
schreibt viele Rechnungen mit beiden Paketen und schlägt bei jeder Abweichung fehl, die dort nicht steht.

Vor dem Einsatz im Betrieb empfiehlt es sich, einige eigene Rechnungen mit beiden Versionen zu speichern und die
Dateien zu vergleichen. Tests, die ganze XML-Dateien vergleichen, müssen vermutlich teilweise angepasst werden.

## Wenn etwas nicht funktioniert

Eine Abweichung, die nicht in der Liste steht, ist ein Fehler in EveryInvoice. Bitte mit einem kurzen Codebeispiel
melden und vorher echte Namen, Bankverbindungen und Steuernummern entfernen.
