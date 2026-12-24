# EveryInvoice

[English](README.md)

Eine freie .NET-Bibliothek, die elektronische Rechnungen liest, schreibt und prüft: XRechnung, ZUGFeRD,
Factur-X und andere Rechnungen nach der europäischen Norm EN 16931.

Sie hat zwei Aufgaben, die sich auch einzeln nutzen lassen.

- **Lesen und Schreiben.** EveryInvoice führt die quelloffenen Pakete ZUGFeRD-csharp und ZUGFeRD.PDF-csharp
  fort, deren Unterstützung am 30. November 2026 endete. Vorhandener Code bleibt unverändert.
- **Prüfen.** EveryInvoice führt die amtlichen Regeldateien unverändert in .NET aus. Dafür sind weder Java
  noch eine Netzverbindung nötig. Gemeldet werden die amtlichen Regelnummern und Texte.

EveryInvoice ist eine frühe Vorschau. Die Pakete liegen noch nicht auf nuget.org. Bis dahin lassen sie sich
mit `dotnet pack` bauen; der Ordner `artifacts/packages` dient dann als Paketquelle.

## Umstieg mit einer Zeile

```xml
<!-- vorher -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- nachher -->
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
```

Für PDF-Dateien wird aus `ZUGFeRD.PDF-csharp` das Paket `EveryInvoice.Pdf`. Die Namensräume heißen weiterhin
`s2industries.ZUGFeRD` und `s2industries.ZUGFeRD.PDF`. Einige Ausgaben unterscheiden sich mit Absicht,
und zwar dort, wo Version 18.0.1 Dateien schrieb, die die amtlichen Regeln ablehnen. Die
[Anleitung zum Umstieg](docs/de/switch-from-zugferd-csharp.md) behandelt das und die weniger einfachen
Fälle.

## Eine Rechnung prüfen

Im Code, mit den Paketen `EveryInvoice.Validation` und `EveryInvoice.Rules.Germany`:

<!-- snippet: check -->
```csharp
var checker = new InvoiceChecker(GermanRules.Current);

using FileStream file = File.OpenRead("invoice.xml");
CheckResult result = checker.Check(file);

Console.WriteLine(result.IsValid ? "Passed" : "Failed");
Console.WriteLine("Rules run: " + string.Join("; ", result.RulesChecked));
foreach (Finding finding in result.Findings)
    Console.WriteLine($"{finding.Severity} {finding.RuleId}: {finding.Message}");
```

Damit werden XRechnungen und reine Rechnungen nach EN 16931 geprüft. Für ZUGFeRD und Factur-X kommt das
Paket `EveryInvoice.Rules.FacturX` hinzu, und die Prüfung erhält beide Regelsätze:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

Auf der Kommandozeile prüft das Werkzeug `EveryInvoice.Cli` all diese Formate ohne weitere Optionen. Mit
`--german` ist der Bericht deutsch:

<!-- snippet: cli/validate-rules-german -->
```console
$ everyinvoice validate --german no-reference.xml
no-reference.xml
  NICHT BESTANDEN nach den unten genannten Regeln
  Art des Dokuments: EN16931 XRechnung (UBL Invoice)
  Regelfehler: 1
    BR-DE-15  [BR-DE-15] Das Element "Buyer reference" (BT-10) muss übermittelt werden.
      Was tun: Käuferreferenz (BT-10) ergänzen. Öffentliche Auftraggeber geben dafür eine Leitweg-ID vor, sonst genügt eine vom Käufer genannte Referenz.
      bei Zeile 2 /Invoice
  Geprüfte Regeln: XML Schema UBL Invoice 2.1; EN 16931 rules (UBL) 1.3.16; XRechnung rules (UBL) 2.6.0
```

Das Ergebnis trennt zwei Dinge. Ein Formatfehler bedeutet, dass das XML selbst falsch aufgebaut ist. Ein
Regelfehler bedeutet, dass das XML in Ordnung ist, der Inhalt aber eine Geschäftsregel verletzt. Mehr
dazu unter [Rechnungen prüfen](docs/de/checking-invoices.md).

## Lesen und Schreiben

<!-- snippet: load -->
```csharp
InvoiceDescriptor loaded = InvoiceDescriptor.Load("xrechnung-ubl.xml");

Console.WriteLine($"{loaded.InvoiceNo} from {loaded.Seller.Name}: {loaded.DuePayableAmount} {loaded.Currency}");
foreach (TradeLineItem line in loaded.TradeLineItems)
    Console.WriteLine($"{line.BilledQuantity} x {line.Name}");
```

<!-- snippet: save -->
```csharp
InvoiceDescriptor invoice = CreateInvoice();

// XRechnung, in one of its two XML formats
invoice.Save("xrechnung-ubl.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
invoice.Save("xrechnung-cii.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);

// ZUGFeRD / Factur-X, profile EN 16931 (called Comfort here)
invoice.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);
```

Wie die Rechnung aufgebaut wird, steht unter [Erste Schritte](docs/de/getting-started.md). ZUGFeRD und
Factur-X als PDF behandelt die Seite [PDF-Rechnungen](docs/de/pdf-invoices.md).

## Länder

| Land | Was geprüft wird | Regeldateien | Stand |
| --- | --- | --- | --- |
| Deutschland | XRechnung 3.0.2 und reine EN 16931, in UBL und CII | enthalten | Gleiches Ergebnis, gleiche Regelnummern und gleiche Fundstellen wie der amtliche Java-Validator bei allen 339 offenen Testdateien, die uns vorliegen. |
| Deutschland, Frankreich | ZUGFeRD 2.5.2 und 2.6 (Factur-X 1.09.2 und 1.10.0), alle Profile von MINIMUM bis EXTENDED | enthalten | Gleiches Ergebnis und gleiche Befunde wie eine Java-Referenz bei 2.600 Dateien je Version. Die meisten sind offene Beispiele, in die unsere Tests Fehler eingebaut haben. |
| Polen | KSeF FA(3): amtliches Schema und die dokumentierten Dateiprüfungen | enthalten | Die Schemaprüfung stimmt mit einer Java-Referenz überein, bis auf 4 von 40.048 Dateien; dort liegt der Fehler vermutlich in der Referenz. Die Dateiprüfungen wurden nie mit KSeF verglichen. |
| Frankreich | Regeln der FNFE-MPE zur Reform | per Abruf | Gleiches Ergebnis wie eine Java-Referenz bei 4.135 Dateien, auch hier meist veränderte Beispiele. |
| Belgien | Peppol BIS Billing 3 und das ältere UBL.BE | Peppol: per Abruf. UBL.BE: selbst abzulegen | Gleiches Ergebnis wie eine Referenz bei 1.076 Peppol-Dateien in UBL je Version und bei 1.047 Dateien in UBL.BE. Peppol-Dateien in CII wurden nicht verglichen. |

Ein Test mit einer getrennt verwahrten, verdeckten Dateisammlung steht noch aus. Für kein Land wurde mit
dem laufenden System einer Finanzverwaltung verglichen. Einzelheiten stehen unter
[Länder und Regeln](docs/de/countries-and-rules.md).

## Pakete

| Paket | Inhalt | Lizenz |
| --- | --- | --- |
| `EveryInvoice` | Rechnungen als XML lesen und schreiben | Apache-2.0 |
| `EveryInvoice.Pdf` | Rechnungen in PDF-Dateien lesen und schreiben | Apache-2.0 |
| `EveryInvoice.Validation` | Die Prüfung, ohne Regeln | Apache-2.0 |
| `EveryInvoice.Rules.EN16931` | Amtliche europäische Regeln, Versionen 1.3.16 und 1.3.17 | EUPL-1.2 |
| `EveryInvoice.Rules.Germany` | Amtliche Regeln der XRechnung, Ausgabe vom 31. August 2026 | Apache-2.0 |
| `EveryInvoice.Rules.FacturX` | Amtliche Regeln für ZUGFeRD / Factur-X, Versionen 2.5.2 und 2.6 | Apache-2.0 |
| `EveryInvoice.Rules.Poland` | Format und Prüfungen für FA(3) | Apache-2.0, Schemata MIT |
| `EveryInvoice.Rules.France` | Unterstützung für die französischen Regeln, ohne die Dateien | Apache-2.0 |
| `EveryInvoice.Rules.Belgium` | Unterstützung für Peppol und UBL.BE, ohne die Dateien | Apache-2.0 |
| `EveryInvoice.Cli` | Der Befehl `everyinvoice` | Apache-2.0, enthaltene Regeln wie oben |

Einige Regeldateien sind nicht enthalten, weil ihre Herausgeber die Weitergabe durch Dritte nicht
eindeutig erlauben. Das betrifft Peppol, die Reform in Frankreich und UBL.BE. Die französischen Dateien
nennen zum Beispiel zwei verschiedene Lizenzen: Apache-2.0 im Repository und EUPL in den Dateien. Für Peppol
und Frankreich lädt `everyinvoice rules fetch` die Dateien vom Herausgeber auf den eigenen Rechner und vergleicht sie mit einer bekannten Prüfsumme. Sie
sind dann für den eigenen Gebrauch bestimmt.

## Grenzen

- Eine bestandene Prüfung bedeutet, dass die genannten Regeln ausgeführt wurden und keine verletzt ist.
  Sie bedeutet nicht, dass eine Rechnung steuerlich oder rechtlich richtig ist, und ist keine Beratung.
- Was nicht in der Datei steht, kann die Prüfung nicht wissen, zum Beispiel ob eine Steuernummer
  existiert oder ob eine Plattform die Rechnung annimmt.
- EveryInvoice versendet und empfängt keine Rechnungen.
- Für die ZUGFeRD-Profile MINIMUM, BASIC WL, BASIC und EXTENDED liefern die deutschen Regeln allein kein
  Ergebnis. Dafür ist `EveryInvoice.Rules.FacturX` hinzuzufügen.
- EveryInvoice prüft das XML in einer PDF-Datei. Ob die Datei gültiges PDF/A ist, wird nicht geprüft.

## Anleitungen

- [Erste Schritte](docs/de/getting-started.md)
- [Umstieg von ZUGFeRD-csharp](docs/de/switch-from-zugferd-csharp.md)
- [Rechnungen prüfen](docs/de/checking-invoices.md)
- [PDF-Rechnungen](docs/de/pdf-invoices.md)
- [Länder und Regeln](docs/de/countries-and-rules.md)
- [Regeln aktualisieren](docs/de/updating-rules.md)
- [Dateien von Fremden](docs/de/hostile-files.md)
- [Veröffentlichen](docs/de/releasing.md), für die Pflege des Repositorys
- [Fragen und Antworten](docs/de/faq.md)
- [Eine Sicherheitslücke melden](SECURITY.md) (englisch)

## Herkunft

`EveryInvoice` und `EveryInvoice.Pdf` enthalten Code von Stephan Stapel und den Mitwirkenden von ZUGFeRD-csharp,
genutzt unter der Apache License 2.0. EveryInvoice ist eine unabhängige Fortführung. Es besteht keine
Verbindung zum ursprünglichen Autor, und EveryInvoice wird von ihm weder empfohlen noch unterstützt.
Einzelheiten stehen in [NOTICE](NOTICE).
