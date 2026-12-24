# Rechnungen prüfen

[English](../en/checking-invoices.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Die Prüfung arbeitet wie der amtliche deutsche Validator. Sie liest das Profil, das die Rechnung angibt, wählt das
passende Szenario, prüft das XML-Format und führt danach die amtlichen Geschäftsregeln aus.

## Der kürzeste Weg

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

Nötig sind `EveryInvoice.Validation` und ein Paket mit Regeln, hier `EveryInvoice.Rules.Germany`. `Check` nimmt einen Stream
oder eine Zeichenkette. Für Dateien ist der Stream richtig, weil dann die Zeichenkodierung der Datei beachtet
wird.

## ZUGFeRD und Factur-X

Die deutschen Regeln gelten für XRechnungen und reine Rechnungen nach EN 16931. ZUGFeRD und Factur-X haben weitere
Profile, von MINIMUM bis EXTENDED. Dafür kommt das Paket `EveryInvoice.Rules.FacturX` hinzu, und die Prüfung erhält beide
Regelsätze, den deutschen zuerst:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

Es entscheidet der erste Regelsatz, der das Profil kennt. Welcher das ist und wann die Version der ZUGFeRD-Regeln
wechselt, steht unter [Länder und Regeln](countries-and-rules.md).

## Formatfehler und Regelfehler

**Formatfehler** bedeuten, dass das XML nicht so aufgebaut ist, wie es das Schema verlangt: ein unbekanntes Element,
eine falsche Reihenfolge, ein Buchstabe an der Stelle einer Zahl. Sie stammen meist aus dem Programm, das die Datei
geschrieben hat, und sind zuerst zu beheben. Wie beim amtlichen Validator werden die deutschen Geschäftsregeln in
diesem Fall nicht ausgeführt. Die Regeln für ZUGFeRD / Factur-X laufen trotzdem. Dort können also zusätzlich
Regelfehler erscheinen, von denen manche nur eine Folge des Formatfehlers sind.

Die Kennungen und Texte der Formatfehler sind nicht die des amtlichen Validators. Beide verwenden `cvc-`-Codes aus
dem Standard XML Schema. Der amtliche Validator nennt für einen Fehler aber oft zwei oder drei, EveryInvoice dagegen einen oder
einen anderen. `cvc-`-Kennungen eignen sich daher nicht für einen Vergleich der beiden. Verglichen wird mit dem amtlichen
Validator, ob eine Datei die Formatprüfung besteht. Jede Abweichung gilt als Fehler in EveryInvoice. Die Kennungen der Regelfehler sind die amtlichen.

**Regelfehler** bedeuten, dass das XML richtig aufgebaut ist, der Inhalt aber eine Regel verletzt: eine fehlende
Leitweg-ID, eine Summe, die nicht aufgeht, eine Umsatzsteuerkategorie ohne Begründung.

Es gibt einen dritten Fall. Kennt keiner der geladenen Regelsätze das Profil, gibt es **kein Ergebnis**. Das steht
dann in `Error`. Passen die allgemeinen europäischen Regeln zum Format, werden deren Befunde zur Information
aufgeführt und mit `IsAdvisory` gekennzeichnet.

Kein Ergebnis gibt es auch, wenn die deutschen Regeln geladen sind und ein Kommentar oder eine Verarbeitungsanweisung eine
deutsche Profilkennung teilt, sodass der amtliche Validator seine Regeln nicht wählen kann. Er
weist eine solche Datei zurück. EveryInvoice fragt dann die folgenden Regelsätze nicht mehr, denn die Regeln für ZUGFeRD /
Factur-X lesen die Kennung als Ganzes und könnten die Datei bestehen lassen. Eine Prüfung nur mit `FacturXRules` oder mit
`--ruleset facturx-2.5.2` auf der Kommandozeile prüft sie weiterhin nach diesen Regeln.

<!-- snippet: results -->
```csharp
CheckResult result = checker.Check(xml);

if (result.IsValid)
{
    Console.WriteLine($"Passed as {result.Scenario}");
}
else if (result.Error is not null)
{
    // No verdict: not readable as XML, or no loaded rule set covers this kind of document.
    Console.WriteLine($"Not checked: {result.Error}");
}
else if (!result.SchemaValid)
{
    // Format errors. The file breaks the XML Schema. Fix these first.
    foreach (Finding f in result.FormatErrors)
        Console.WriteLine($"Line {f.Line}: {f.Message}");
}
else
{
    // Rule errors. The file is well built, but its content breaks a business rule.
    foreach (Finding f in result.RuleFindings.Where(f => f.IsBlocking))
        Console.WriteLine($"{f.RuleId}: {f.Message} ({f.Location})");
}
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
// The rules that apply on a day, here the day of the invoice
var byDate = new InvoiceChecker(GermanRules.ForDate(new DateTime(2027, 1, 15)));

// Several rule sets: for each invoice, the first one that knows its profile decides
var german = new InvoiceChecker(GermanRules.Current, En16931Rules.Current);

// Only the European base rules, for invoices that declare no national profile
var european = new InvoiceChecker(En16931Rules.Current);

foreach (RuleSet rules in GermanRules.All)
    Console.WriteLine($"{rules.Info}, from {rules.Info.ValidFrom:yyyy-MM-dd}: {rules.Info.Origin}");
```

Auch eigene Schematron-Regeln sind möglich, etwa wenn ein Kunde eine bestimmte Form der Bestellnummer verlangt. Ein
Ordner mit `.sch`-Dateien ist ein Regelsatz:

<!-- snippet: own-rules -->
```csharp
RuleSet ourRules = RuleSet.FromDirectory("our-rules");
CheckResult result = new InvoiceChecker(ourRules).Check(xml);
```

Die Datei in diesem Ordner:

<!-- snippet: own-rule.sch -->
```xml
<schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
  <ns prefix="ubl" uri="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>
  <ns prefix="cac" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"/>
  <ns prefix="cbc" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"/>
  <pattern>
    <rule context="/ubl:Invoice">
      <assert id="OUR-1" flag="fatal" test="starts-with(cac:OrderReference/cbc:ID, 'PO-')">[OUR-1] The order number must start with PO-.</assert>
    </rule>
  </pattern>
</schema>
```

Ein solcher Regelsatz führt nur die eigenen Regeln aus, ohne Formatprüfung. Die amtlichen Regeln laufen getrennt
davon.

## Geschwindigkeit

Das Laden der Regeln dauert viel länger als eine Prüfung. Die Regeln werden beim ersten Gebrauch geladen, daher ist
die erste Rechnung langsam und jede weitere schnell. Ein `InvoiceChecker` sollte einmal erzeugt und behalten werden,
zum Beispiel als Singleton. In einer Webanwendung hilft es, beim Start eine Beispielrechnung zu prüfen, damit nicht
der erste Benutzer wartet.

Auf einem stark ausgelasteten Buildrechner mit vier Kernen dauerte die erste Prüfung rund eine Sekunde, jede weitere bei
einer Rechnung mit einer Position rund eine Millisekunde. Große Rechnungen brauchen länger. Aussagekräftig ist nur eine
Messung mit eigenen Dateien.

## Mehrere Threads

`InvoiceChecker` und `RuleSet` können von beliebig vielen Threads gleichzeitig verwendet werden. Ein `CheckResult`
ändert sich nach der Rückgabe nicht mehr.

<!-- snippet: reuse -->
```csharp
// Loading the rules takes far longer than a check. Create one checker and keep it.
private static readonly InvoiceChecker Checker = new(GermanRules.Current);

public static IReadOnlyDictionary<string, bool> CheckMany(IEnumerable<string> files)
{
    var verdicts = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
    Parallel.ForEach(files, file =>
    {
        using FileStream stream = File.OpenRead(file);
        verdicts[file] = Checker.Check(stream).IsValid;
    });
    return verdicts;
}
```

Für die Klassen zum Lesen und Schreiben gilt das nicht: Ein `InvoiceDescriptor` darf nicht von zwei Threads
zugleich geändert werden.

## Auf der Kommandozeile

Ein Formatfehler:

<!-- snippet: cli/validate-format -->
```console
$ everyinvoice validate bad-format.xml
bad-format.xml
  FAILED the format check
  Kind of document: EN16931 XRechnung (UBL Invoice)
  Format errors (the file does not follow its XML format): 1
    cvc-complex-type.2.4.a  Element 'IssuedOn' is not allowed at this place in 'Invoice'. Expected here: CopyIndicator, UUID, IssueDate.
      at line 6 /Invoice/IssuedOn
  The business rules were not run because of the format errors.
  Rules run: XML Schema UBL Invoice 2.1
```

Viele Dateien, mit einer JSON-Zeile je Datei:

<!-- snippet: cli/batch -->
```console
$ everyinvoice validate --batch list.txt --out results.jsonl
$ cat results.jsonl
{"file":"invoice.xml","valid":true,"scenario":"EN16931 XRechnung (UBL Invoice)","schemaValid":true,"findings":[],"error":null}
{"file":"no-reference.xml","valid":false,"scenario":"EN16931 XRechnung (UBL Invoice)","schemaValid":true,"findings":[{"id":"BR-DE-15","severity":"fatal","location":"/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]","message":"[BR-DE-15] Das Element \"Buyer reference\" (BT-10) muss übermittelt werden."}],"error":null}
```

Der Rückgabewert ist 0, wenn alle Dateien bestanden haben, 1, wenn mindestens eine nicht bestanden hat, und 2, wenn
der Befehl selbst nicht ausgeführt werden konnte. `everyinvoice --help` nennt alle Optionen.
