# Länder und Regeln

[English](../en/countries-and-rules.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Wie gut jedes Land getestet ist, steht mit Zahlen unter [Countries](../countries.md) (englisch).

## Ab wann ist die E-Rechnung Pflicht?

Die Tabelle nennt die wichtigsten Termine für Rechnungen zwischen Unternehmen im selben Land. In jedem Land gibt es
Ausnahmen. Bitte den eigenen Fall mit der Steuerberatung klären.

| Land | Wichtigste Termine | Quelle |
| --- | --- | --- |
| Deutschland | Empfang: seit 1. Januar 2025. Ausstellung: ab 1. Januar 2027 bei einem Gesamtumsatz von mehr als 800.000 Euro im Vorjahr, für alle anderen ab 1. Januar 2028. | [§ 27 Abs. 38 UStG](https://www.gesetze-im-internet.de/ustg_1980/__27.html) |
| Belgien | Seit 1. Januar 2026, in der Regel über Peppol. | [einvoice.belgium.be](https://einvoice.belgium.be/en/article/when-e-invoicing-mandatory) |
| Frankreich | Empfang: alle seit 1. September 2026. Ausstellung: große und mittelgroße Unternehmen seit 1. September 2026, kleine ab 1. September 2027. | [economie.gouv.fr](https://www.economie.gouv.fr/tout-savoir-sur-la-facturation-electronique-pour-les-entreprises) |
| Polen | Empfang über KSeF: seit 1. Februar 2026. Ausstellung über KSeF: seit 1. Februar 2026 bei mehr als 200 Millionen PLN Umsatz im Jahr 2024, für andere seit 1. April 2026, für sehr kleine Verkäufer (bis 10.000 PLN im Monat) ab 1. Januar 2027. | Finanzministerium: [Umfang](https://ksef.podatki.gov.pl/informacje-ogolne-ksef-20/zakres-obowiazkowego-ksef/), [Stufen](https://ksef.podatki.gov.pl/etapy-wdrozenia-ksef/) |

Zuletzt nachgesehen am 24. Dezember 2026.

## Welche Regeln es gibt

| Regeln | Version | In einem Paket | Name für `--ruleset` |
| --- | --- | --- | --- |
| EN 16931 (CEN/TC 434) | 1.3.16, 1.3.17 | ja, EUPL-1.2 | `cen-1.3.16`, `cen-1.3.17` |
| XRechnung (KoSIT) | 3.0.2, Ausgabe 2026-08-31, Schematron 2.6.0 | ja, Apache-2.0 | `xrechnung` |
| ZUGFeRD / Factur-X (FeRD, FNFE-MPE) | 2.5.2 / 1.09.2, 2.6 / 1.10.0 | ja, Apache-2.0 | `facturx-2.5.2`, `facturx-2.6` |
| KSeF FA(3) (polnisches Finanzministerium) | 1-0E | ja, MIT | `ksef-fa3` |
| Peppol BIS Billing 3 (OpenPeppol) | 3.0.22, 3.1.0 | nein, abrufen | `peppol-3.0.22`, `peppol-3.1.0` |
| Reform in Frankreich (FNFE-MPE) | 1.4.0.04 | nein, per Abruf | `fr-ctc-1.4.0.04` |
| UBL.BE (Softwarehersteller, nicht amtlich) | 1.31 | nein, selbst ablegen | `ubl.be-1.31` |

`everyinvoice rules list` zeigt diese Liste mit dem Stand auf dem eigenen Rechner.

## Deutschland

`GermanRules.Current` enthält die Szenarien des Validators, den die KoSIT veröffentlicht: XRechnung mit ihrer
Extension und reine Rechnungen nach EN 16931, jeweils in UBL und CII. Verwendet werden die europäischen Regeln in
der Version, die die deutsche Ausgabe nennt, auch wenn schon eine neuere erschienen ist.

Peppol-Rechnungen und die ZUGFeRD-Profile MINIMUM, BASIC WL, BASIC und EXTENDED gehören nicht dazu. Für sie gibt es kein
Ergebnis, solange die passenden Regeln nicht hinzugefügt werden.

## ZUGFeRD und Factur-X

ZUGFeRD und Factur-X sind dasselbe Format unter einem deutschen und einem französischen Namen. Das Paket
`EveryInvoice.Rules.FacturX` enthält die Regeln für alle fünf Profile. In Deutschland ist dies die übliche Prüfung:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

Welche Regeln entscheiden, hängt vom Profil ab, das die Rechnung angibt:

| Profil | Es entscheiden |
| --- | --- |
| MINIMUM, BASIC WL, BASIC, EXTENDED | `FacturXRules` |
| EN 16931 (in der Bibliothek Comfort genannt) | `GermanRules`, weil sie zuerst stehen. Eine reine Rechnung nach EN 16931 gibt dasselbe Profil an |
| XRECHNUNG | `GermanRules` |

`FacturXRules.Current` ist die Version, die nach der Uhr des Rechners heute gilt: 2.5.2 seit 1. September 2026, 2.6 ab
4. Januar 2027. Gewählt wird sie beim Lesen der Eigenschaft. Ein Programm, das wochenlang läuft und seine Prüfung behält,
bleibt bei der alten Version. Nach einem solchen Stichtag ist die Prüfung daher neu zu erzeugen. Bei
`FacturXRules.For(date)` wird der Tag angegeben, zum Beispiel das Rechnungsdatum.

Eine bestandene Prüfung sagt nicht, dass ein Profil für den eigenen Zweck genügt. MINIMUM und BASIC WL enthalten keine
Rechnungspositionen, und das Bundesfinanzministerium [nimmt sie von den E-Rechnungen aus](https://www.bundesfinanzministerium.de/Content/DE/FAQ/e-rechnung.html).

## Regeln, die abgerufen werden müssen

Die Herausgeber dieser Dateien erlauben die Weitergabe durch Dritte nicht eindeutig. Deshalb stecken sie in keinem
Paket. Für Peppol lädt das Werkzeug sie vom Herausgeber, zeigt die Bedingungen und fragt vorher:

```bash
everyinvoice rules fetch peppol-3.0.22
```

Gespeichert werden die Dateien nur, wenn ihre Prüfsummen bekannt sind. Sie liegen dann im Ordner `everyinvoice/rules` der
lokalen Anwendungsdaten oder in dem Ordner, den die Variable `EVERYINVOICE_RULES` nennt. In eigene Pakete oder Repositorys
gehören sie nicht, solange der Herausgeber das nicht erlaubt.

Im Code wird der Ordner angegeben:

<!-- snippet: fetched-rules -->
```csharp
string folder = Environment.GetEnvironmentVariable("EVERYINVOICE_RULES")!;
RuleSet peppol = BelgianRules.LoadPeppol(folder, "3.0.22");
var checker = new InvoiceChecker(GermanRules.Current, peppol);
```

Die französischen Dateien lädt `everyinvoice rules fetch fr` auf dieselbe Weise. Für UBL.BE gibt es keinen
Abruf: Dort sagt der Befehl, woher die Dateien kommen und wohin sie gehören. Die Ordner sind:

| Regeln | Ordner unterhalb des Regelordners | Im Code |
| --- | --- | --- |
| Reform in Frankreich | `fr/UBL`, `fr/CII`, `fr/Factur-X` | `FrenchRules.Load(folder)` |
| UBL.BE | `be/ubl.be-1.31/GLOBALUBL.BE.sch` | `BelgianRules.LoadUblBe(folder)` |

## Frankreich

Die Regeln zur Reform stammen von der FNFE-MPE, dem französischen Forum für Standards. Ihre Angaben zur Lizenz
widersprechen sich. Das [Repository](https://github.com/fnfempe/France_RFE) nennt Apache-2.0. In den Dateien selbst steht
EUPL 1.4.0, und eine EUPL mit dieser Nummer gibt es nicht. Bis das geklärt ist, sind die Dateien selbst beim Herausgeber
zu holen. Factur-X-Rechnungen außerhalb der Reformregeln lassen sich mit `EveryInvoice.Rules.FacturX` prüfen.

## Belgien

Belgien hat keine eigene nationale Regeldatei. Rechnungen zwischen Unternehmen folgen in der Regel Peppol BIS Billing 3,
dessen Regeln auch belgische Unternehmensnummern prüfen. Version 3.0.22 gilt bis 21. Februar 2027, Version 3.1.0 ab
22. Februar 2027.

## Polen

Polen verwendet ein eigenes Format, FA(3), und jede Rechnung läuft über das staatliche System KSeF. Das Paket
`EveryInvoice.Rules.Poland` liest, schreibt und prüft FA(3)-Dateien und wandelt sie in das Rechnungsmodell dieser Bibliothek
um und zurück.

<!-- snippet: poland -->
```csharp
ToFa3Result conversion = Fa3Converter.ToFa3(invoice, new Fa3Options { SystemInfo = "My shop 1.0" });

// FA(3) and EN 16931 do not cover the same things. The notes say what was changed, assumed or left out.
foreach (Fa3Note note in conversion.Notes)
    Console.WriteLine(note);

using var xml = new MemoryStream();
conversion.Invoice.Save(xml);
xml.Position = 0;
CheckResult result = new InvoiceChecker(PolishRules.Fa3).Check(xml);
```

Über die Beträge sagt eine bestandene Prüfung nichts aus. KSeF rechnet nicht nach und weist eine Rechnung wegen
Rechenfehlern nicht ab, so das [Handbuch des Ministeriums, Teil II](https://ksef.podatki.gov.pl/media/rronoxyt/podrecznik-ksef-20-cz-ii-wystawianie-i-otrzymywanie-faktur-w-ksef-06082026.pdf)
(August 2026, Seite 19). Auch EveryInvoice meldet bei FA(3) keine falschen Summen. Sie sind im eigenen Programm zu prüfen.

Das Paket sendet nichts an KSeF. KSeF führt eigene Prüfungen durch, die sich ohne Verbindung nicht nachbilden lassen, zum
Beispiel auf doppelte Rechnungen und auf Berechtigungen.
