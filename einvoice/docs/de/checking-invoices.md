# Rechnungen prüfen

[English](../en/checking-invoices.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Die Prüfung arbeitet wie der amtliche deutsche Validator. Sie liest das Profil, das die Rechnung angibt, wählt das
passende Szenario, prüft das XML-Format und führt danach die amtlichen Geschäftsregeln aus.

## Der kürzeste Weg

<!-- snippet: check -->
```csharp
.
```

Nötig sind `Resibo.Validation` und ein Paket mit Regeln, hier `Resibo.Rules.Germany`. `Check` nimmt einen Stream
oder eine Zeichenkette. Für Dateien ist der Stream richtig, weil dann die Zeichenkodierung der Datei beachtet
wird.

## Formatfehler und Regelfehler

**Formatfehler** bedeuten, dass das XML nicht so aufgebaut ist, wie es das Schema verlangt: ein unbekanntes Element,
eine falsche Reihenfolge, ein Buchstabe an der Stelle einer Zahl. Sie stammen meist aus dem Programm, das die Datei
geschrieben hat. Wie beim amtlichen Validator werden die Geschäftsregeln in diesem Fall nicht ausgeführt. Zuerst
ist also das Format zu berichtigen.

**Regelfehler** bedeuten, dass das XML richtig aufgebaut ist, der Inhalt aber eine Regel verletzt: eine fehlende
Leitweg-ID, eine Summe, die nicht aufgeht, eine Umsatzsteuerkategorie ohne Begründung.

Es gibt einen dritten Fall. Kennt keiner der geladenen Regelsätze das Profil, gibt es **kein Ergebnis**. Das steht
dann in `Error`. Passen die allgemeinen europäischen Regeln zum Format, werden deren Befunde zur Information
aufgeführt und mit `IsAdvisory` gekennzeichnet.

<!-- snippet: results -->
```csharp
.
```

## Das Ergebnisobjekt

| Eigenschaft von `CheckResult` | Bedeutung |
| --- | --- |
| `IsValid` | Ein Szenario passt, das Format stimmt und kein Befund ist ein Fehler |
| `Scenario` | Die erkannte Art des Dokuments, zum Beispiel `EN16931 XRechnung (CII)` |
| `SchemaValid` | Die Datei hat die Formatprüfung bestanden |
| `Findings` | Alle Befunde, in der Reihenfolge des amtlichen Validators |
| `FormatErrors`, `RuleFindings` | Dieselben Befunde, zweigeteilt |
| `RulesChecked` | Die ausgeführten Regeln mit ihren Versionen |
| `Error` | Warum es kein Ergebnis gibt, sonst `null` |
| `ProfileId` | Das Profil, das die Rechnung angibt (BT-24) |

| Eigenschaft von `Finding` | Bedeutung |
| --- | --- |
| `RuleId` | Amtliche Regelnummer wie `BR-DE-15`. Formatfehler haben Codes mit `cvc-` |
| `Severity` | Siehe unten |
| `Message` | Der amtliche Text, in der Sprache der Regeldatei |
| `Location`, `Line` | XPath und Zeile im XML, soweit bekannt |
| `Hint`, `HintGerman` | Eigene kurze Erläuterung zu häufigen Regeln, nicht amtlich |
| `IsBlocking` | Dieser Befund allein genügt für ein negatives Ergebnis |

`RulesChecked` gehört mit ins Archiv oder Protokoll. „Bestanden“ sagt wenig aus, wenn die Versionen der Regeln
nicht dabeistehen.

## Schweregrade

| Schweregrad | Rechnung fällt durch |
| --- | --- |
| `Information` | nein |
| `Warning` | nein |
| `Error` | ja |
| `Fatal` | ja |

Der Schweregrad ist der aus der amtlichen deutschen Konfiguration. Er kann von dem der Regeldatei abweichen. Bei
einer Warnung fällt die Rechnung nicht durch, der Empfänger kann sie trotzdem ablehnen.

## Regeln auswählen

<!-- snippet: choose-rules -->
```csharp
.
```

Auch eigene Schematron-Regeln sind möglich, etwa wenn ein Kunde eine bestimmte Form der Bestellnummer verlangt. Ein
Ordner mit `.sch`-Dateien ist ein Regelsatz:

<!-- snippet: own-rules -->
```csharp
.
```

Die Datei in diesem Ordner:

<!-- snippet: own-rule.sch -->
```xml
.
```

Ein solcher Regelsatz führt nur die eigenen Regeln aus, ohne Formatprüfung. Die amtlichen Regeln laufen getrennt
davon.

## Geschwindigkeit

Das Laden der Regeln dauert viel länger als eine Prüfung. Die Regeln werden beim ersten Gebrauch geladen, daher ist
die erste Rechnung langsam und jede weitere schnell. Ein `InvoiceChecker` sollte einmal erzeugt und behalten werden,
zum Beispiel als Singleton. In einer Webanwendung hilft es, beim Start eine Beispielrechnung zu prüfen, damit nicht
der erste Benutzer wartet.

SPEED_DE

## Mehrere Threads

`InvoiceChecker` und `RuleSet` können von beliebig vielen Threads gleichzeitig verwendet werden. Ein `CheckResult`
ändert sich nach der Rückgabe nicht mehr.

<!-- snippet: reuse -->
```csharp
.
```

Für die Klassen zum Lesen und Schreiben gilt das nicht: Ein `InvoiceDescriptor` darf nicht von zwei Threads
zugleich geändert werden.

## Auf der Kommandozeile

Ein Formatfehler:

<!-- snippet: cli/validate-format -->
```console
.
```

Viele Dateien, mit einer JSON-Zeile je Datei:

<!-- snippet: cli/batch -->
```console
.
```

Der Rückgabewert ist 0, wenn alle Dateien bestanden haben, 1, wenn mindestens eine nicht bestanden hat, und 2, wenn
der Befehl selbst nicht ausgeführt werden konnte. `resibo --help` nennt alle Optionen.
