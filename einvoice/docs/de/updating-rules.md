# Regeln aktualisieren

[English](../en/updating-rules.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Die amtlichen Regeln ändern sich etwa ein- bis zweimal im Jahr. In EveryInvoice sind sie Daten und kein Code. Eine
Aktualisierung ändert daher nicht, wie das eigene Programm die Bibliothek aufruft.

## Mit einem neuen Paket

`EveryInvoice.Rules.Germany`, `EveryInvoice.Rules.EN16931` und `EveryInvoice.Rules.FacturX` werden aktualisiert wie jedes andere Paket. Ein
neues Paket behält ältere Ausgaben, soweit sie noch gebraucht werden. `GermanRules.ForDate` wählt die Ausgabe für einen Tag:

<!-- snippet: choose-rules -->
```csharp
// The rules that apply on a day, here the day of the invoice
var byDate = new InvoiceChecker(GermanRules.ForDate(new DateTime(2027, 1, 15)));

// Several rule sets: for each invoice, the first one that knows its profile decides
var german = new InvoiceChecker(GermanRules.Current, En16931Rules.Current);

// Only the European base rules, for invoices that declare no national profile
var european = new InvoiceChecker(En16931Rules.Current);

foreach (RuleSet rules in GermanRules.All)
    Console.WriteLine($"{rules.Info}, from {rules.Info.ValidFrom:yyyy-MM-dd}: {rules.Info.Origin}");
```

`GermanRules.Current` ist die neueste Ausgabe im Paket. Sie kann sich mit einer Aktualisierung ändern, auch bevor die neue Ausgabe
gilt. Soll das Ergebnis immer gleich bleiben, wird die Ausgabe beim Namen genannt, zum Beispiel
`GermanRules.XRechnung_2026_08_31`.

`FacturXRules.Current` arbeitet anders: Es ist die Version, die heute gilt. Sie kann von einem Tag auf den anderen
wechseln, auch ohne neues Paket, das nächste Mal am 4. Januar 2027. `FacturXRules.For` nimmt einen Tag entgegen, und
`FacturXRules.Version2_5_2` und `Version2_6` nennen eine Version.

## Ohne auf ein Paket zu warten

`RuleSet.FromDirectory` und die Option `--rules` führen Regeldateien aus einem Ordner aus.

- Ein Ordner mit einer `scenarios.xml` wird so ausgeführt, wie diese Datei es vorgibt. So ist die
  [Konfiguration der KoSIT](https://github.com/itplr-kosit/validator-configuration-xrechnung/releases) aufgebaut.
- Jeder andere Ordner muss Schematron-Dateien (`.sch`) enthalten.

Der Download der KoSIT enthält übersetzte Regeln (`.xsl`). EveryInvoice braucht deren Quelltext. Dazu werden das
[XRechnung-Schematron](https://github.com/itplr-kosit/xrechnung-schematron/releases) und die
[Regeln zu EN 16931](https://github.com/ConnectingEurope/eInvoicing-EN16931/releases) in den Versionen, die in den
Versionshinweisen stehen, in denselben Ordner entpackt. Der Bericht nennt dann die Namen der Regeldateien und nicht ihre
Versionen. Diese sollten daher gesondert festgehalten werden.

```bash
everyinvoice validate --rules ./xrechnung-new invoice.xml
```

Regeldateien sind Programme. Geladen werden sollten nur Dateien aus vertrauenswürdiger Quelle.

## Wie das Projekt neue Regeln bemerkt

Eine Aufgabe in diesem Repository prüft jede Woche, ob die Herausgeber etwas Neueres veröffentlicht haben als die Versionen
in `eng/rules-watch.json`. Für jeden Regelsatz mit einer neuen Version führt sie die Änderung aus, startet die Tests und
öffnet einen Pull Request mit dem Ergebnis. Sie führt ihn nie selbst zusammen. Ein Mensch liest das Ergebnis und entscheidet.

| Regeln | Was die Aufgabe ändert |
| --- | --- |
| EN 16931, XRechnung | Legt die neuen Dateien neben die älteren Versionen und macht sie zu den aktuellen |
| Schema FA(3) für Polen | Ersetzt die Dateien, weil die Adresse des Formats gleich bleibt |
| Peppol | Ergänzt Adresse und Prüfsummen. Die Dateien bleiben beim Herausgeber, die Vorgabe ändert sich nicht |
| Reform in Frankreich | Ersetzt Adresse und Prüfsummen. Die Dateien bleiben beim Herausgeber |
| ZUGFeRD und Factur-X | Nichts. Die Aufgabe legt ein Issue an, siehe unten |
| UBL.BE | Nichts. Es gibt kein öffentliches Repository, das sich beobachten lässt |

Kann die Aufgabe eine Änderung nicht ausführen, etwa weil ein Herausgeber eine Datei verschoben oder eine Lizenz geändert hat,
steht das in einem Issue mit dem Titel "Rules: something to do by hand".

## Für die Pflege des Projekts

### Wenn die Aufgabe einen Pull Request öffnet

1. Das Ergebnis am Anfang lesen: "All tests passed" oder "Something failed".
2. Die Punkte unter "Before you merge" lesen. Dort steht, was das Skript nicht entscheiden kann, zum Beispiel ab welchem Tag die
   Regeln gelten.
3. Die Versionshinweise des Herausgebers lesen.
4. Den Pull Request schließen und wieder öffnen. Das startet den normalen Build, den GitHub für eine Aufgabe nicht startet.
5. Mit dem amtlichen Validator vergleichen, siehe `eng/oracle`. Die Tests allein belegen nicht das gleiche Ergebnis für eine neue
   Version.
6. Den Pull Request zusammenführen oder schließen. Einen geschlossenen öffnet die Aufgabe für dieselbe Version nicht noch einmal.
7. Ein Release anlegen, siehe [Veröffentlichen](releasing.md).

Eigene Änderungen gehören in den Zweig des Pull Requests. Die Aufgabe lässt diesen Zweig dann unverändert.
Meldet GitHub einen Konflikt, etwa nach dem Zusammenführen einer anderen Aktualisierung, unter **Actions** die Aufgabe
**Rule updates** von Hand starten. Sie führt die Änderung dann auf dem aktuellen Stand neu aus.

### ZUGFeRD und Factur-X von Hand

1. Das neue Paket von [ferd-net.de](https://www.ferd-net.de) holen.
2. Die Lizenz lesen und den Tag, ab dem die Version gilt.
3. Die Dateien für XML Schema und Schematron unverändert in einen neuen Ordner unter `src/EveryInvoice.Rules.FacturX/rules` legen. Der
   Name besteht aus der ZUGFeRD-Version, einem Unterstrich und der Factur-X-Version, zum Beispiel `2.6_1.10.0`. Die Ordner darin
   heißen wie dort.
4. Die Beispielrechnungen und die Spezifikation nicht hinzufügen.
5. Die Version in `FacturXRules.cs` eintragen, mit dem Tag.
6. Den Ordner in `NOTICE.txt` und in `eng/check-packages.py` eintragen.
7. Die Prüfsummen der Dateien in `tests/EveryInvoice.Validation.Tests/data/rule-files.sha256` eintragen.
8. Die Tabellen in beiden README-Dateien und unter [Länder und Regeln](countries-and-rules.md) ändern, in beiden Sprachen.
9. Den Ordnernamen aus dem Issue unter `names` in `eng/rules-watch.json` ergänzen. Die Aufgabe schließt das Issue dann.
10. Die Tests ausführen und mit dem amtlichen Validator vergleichen, siehe `eng/oracle`.

### Dieselbe Änderung auf dem eigenen Rechner

`list` zeigt, was neu ist. `apply` führt die Änderung für einen Regelsatz aus. Gelingt sie nicht ganz, ändert das Skript nichts.

```bash
python3 eng/rules-update.py list
python3 eng/rules-update.py apply xrechnung
```

Das Skript findet die Stellen an ihrem Text. Wird eine davon umgeschrieben, schlägt der Build fehl und nennt sie. Dann muss
`eng/rules-update.py` angepasst werden.
