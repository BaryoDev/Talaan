# Regeln aktualisieren

[English](../en/updating-rules.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Die amtlichen Regeln ändern sich etwa ein- bis zweimal im Jahr. In Resibo sind sie Daten und kein Code. Eine
Aktualisierung ändert daher nicht, wie das eigene Programm die Bibliothek aufruft.

## Mit einem neuen Paket

`Resibo.Rules.Germany`, `Resibo.Rules.EN16931` und `Resibo.Rules.FacturX` werden aktualisiert wie jedes andere Paket. Ein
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

Der Download der KoSIT enthält übersetzte Regeln (`.xsl`). Resibo braucht deren Quelltext. Dazu werden das
[XRechnung-Schematron](https://github.com/itplr-kosit/xrechnung-schematron/releases) und die
[Regeln zu EN 16931](https://github.com/ConnectingEurope/eInvoicing-EN16931/releases) in den Versionen, die in den
Versionshinweisen stehen, in denselben Ordner entpackt. Der Bericht nennt dann die Namen der Regeldateien und nicht ihre
Versionen. Diese sollten daher gesondert festgehalten werden.

```bash
resibo validate --rules ./xrechnung-new invoice.xml
```

Regeldateien sind Programme. Geladen werden sollten nur Dateien aus vertrauenswürdiger Quelle.

## Wie das Projekt neue Regeln bemerkt

Eine Aufgabe in diesem Repository vergleicht jede Woche die Versionen in `eng/rules-watch.json` mit den
Veröffentlichungen der Herausgeber. Gibt es etwas Neues, legt sie ein Issue an. Die Regeln ändert sie nicht selbst: Ein
Mensch oder ein Agent fügt die Dateien hinzu, und vor einer Veröffentlichung vergleichen Tests die Ergebnisse mit dem
amtlichen Java-Validator. Für ZUGFeRD / Factur-X und UBL.BE gibt es kein öffentliches Repository der
Herausgeber, sie werden von Hand geprüft.

## Für die Pflege des Projekts

1. Die unveränderten Dateien in einen neuen Ordner unter `rules` in `src/Resibo.Rules.Germany`,
   `src/Resibo.Rules.EN16931` oder `src/Resibo.Rules.FacturX` legen. Eine veröffentlichte Version wird nicht
   überschrieben.
2. Die Ausgabe in `GermanRules`, `En16931Rules` oder `FacturXRules` eintragen, mit dem Tag, ab dem sie gilt.
3. `NOTICE.txt` und die Lizenz der neuen Dateien prüfen.
4. Mit dem amtlichen Validator vergleichen, siehe `eng/oracle`.
5. Die Version in `eng/rules-watch.json` sowie die Tabellen im README und unter
   [Länder und Regeln](countries-and-rules.md) ändern, in beiden Sprachen. Ein neuer Ordnername für ZUGFeRD gehört auch
   in `eng/check-packages.py`.
