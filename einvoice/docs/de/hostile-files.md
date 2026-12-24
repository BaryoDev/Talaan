# Dateien von Fremden

[English](../en/hostile-files.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Eine Rechnungsdatei kann jeder schicken. EveryInvoice behandelt deshalb jede Datei so, als stamme sie von einem Angreifer.

## Was die Bibliothek tut

- Dateien mit einer DTD werden abgelehnt. Entitäten werden nie aufgelöst.
- Nichts in einer Rechnung kann die Bibliothek dazu bringen, eine andere Datei oder eine Netzverbindung zu öffnen.
- Tiefe Verschachtelung endet mit einem Fehler und nicht mit einem Stapelüberlauf.

| Grenze | Prüfung | Lesen mit `InvoiceDescriptor.Load` |
| --- | --- | --- |
| Größe des XML | 200 MB | 512 MB |
| Verschachtelte Elemente | 256 Ebenen | 256 Ebenen |
| Elemente, Attribute und Texte | 5 Millionen | keine eigene Grenze |
| Ein regulärer Ausdruck einer Regel | 2 Sekunden | entfällt |
| Aufwand für eine Regeldatei | eine feste Zahl von Schritten | entfällt |

| Grenze | `EmbeddedInvoice.Extract` |
| --- | --- |
| Größe des PDF | 500 MB |
| Größe des enthaltenen XML | 20 MB oder der Wert von `maxXmlBytes` |
| Aufwand für das Lesen des PDF | wächst mit der Größe der Datei |

Bis auf `maxXmlBytes` sind diese Grenzen fest. Sie halten Dateien auf, die den Prozess zum Absturz bringen würden. Sie sorgen nicht dafür, dass
jede Datei wenig Aufwand macht.

## Was die Anwendung tun sollte

- **Eine kleinere Größe festlegen.** Echte Rechnungen haben selten mehr als einige Megabyte, mit Anhängen vielleicht 20.
  Größere Dateien sollten gar nicht erst übergeben werden.
- **Die Zahl gleichzeitiger Prüfungen begrenzen.** Eine Prüfung lässt sich nicht abbrechen. Ist eine feste Zeitgrenze
  nötig, gehört die Prüfung in einen eigenen Prozess.
- **Für empfangene PDF-Dateien `EmbeddedInvoice` verwenden.** `InvoicePdfProcessor.LoadFromPdf` liest das PDF mit
  PDFsharp, einer allgemeinen PDF-Bibliothek ohne diese Grenzen.
- **`EmbeddedInvoice.Note` beachten.** Ein PDF kann eine Rechnung in mehreren Formaten enthalten. Verglichen werden nur
  fünf Werte. In der nicht verwendeten Datei kann daher zum Beispiel eine andere Bankverbindung stehen. Bezahlt werden
  sollte nach der geprüften Datei.
- **Dem Inhalt nicht vertrauen.** Texte, Links, Bankverbindungen und Dateinamen in einer Rechnung stammen vom Absender. Vor
  der Anzeige sind sie zu maskieren. Eine bestandene Prüfung sagt nichts darüber, wer die Rechnung geschickt hat.

## Welche Fehler zu erwarten sind

`InvoiceChecker.Check` wirft bei einer fehlerhaften Rechnung keine Ausnahme. Ist die Datei kein XML, hat das Ergebnis
`IsValid = false` und einen Text in `Error`. Beim Herausnehmen des XML aus einem PDF gibt es dagegen Ausnahmen:

<!-- snippet: incoming -->
```csharp
byte[] bytes = File.ReadAllBytes("incoming");
try
{
    if (EmbeddedInvoice.IsPdf(bytes)) bytes = EmbeddedInvoice.Extract(bytes).Xml;
    result = checker.Check(new MemoryStream(bytes));   // does not throw for a bad invoice
}
catch (InvalidDataException e)
{
    problem = e.Message;   // damaged PDF, password, or no invoice inside
}
```

`InvoiceDescriptor.Load` wirft verschiedene Ausnahmen, wie schon in ZUGFeRD-csharp. Bei Dateien von Fremden werden sie am
besten an einer Stelle abgefangen:

<!-- snippet: load-untrusted -->
```csharp
InvoiceDescriptor? invoice = null;
try
{
    invoice = InvoiceDescriptor.Load("incoming.xml");
}
catch (Exception e)
{
    // Not XML, a DTD, an unknown format, or a value that cannot be read.
    Console.Error.WriteLine($"Not a readable invoice: {e.Message}");
}
```

## Ein Problem melden

Braucht eine Datei viel zu viel Zeit oder Speicher, bitte [vertraulich melden](../../SECURITY.md).
