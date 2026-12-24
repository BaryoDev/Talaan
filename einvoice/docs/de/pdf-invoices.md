# PDF-Rechnungen

[English](../en/pdf-invoices.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Eine Rechnung nach ZUGFeRD oder Factur-X ist eine PDF-Datei, in der die Rechnungsdaten als XML stecken. Zum Lesen und
Schreiben dient das Paket `EveryInvoice.Pdf`. Um das XML herauszunehmen und zu prüfen, genügt `EveryInvoice.Validation`.

## Schreiben

Das PDF zeichnet das eigene Programm. EveryInvoice fügt das XML und die Metadaten hinzu.

<!-- snippet: pdf-write -->
```csharp
InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

// plain.pdf is the page people read. The XML is added to it.
await InvoicePdfProcessor.SaveToPdfAsync("invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort,
    ZUGFeRDFormats.CII, "plain.pdf", invoice);
```

Es gibt auch Überladungen für Streams und ohne `async`. Für ZUGFeRD und Factur-X ist immer CII zu verwenden. Eine
XRechnung an einen öffentlichen Auftraggeber wird üblicherweise als XML und nicht in einem PDF gesendet.

## Lesen

<!-- snippet: pdf-read -->
```csharp
InvoiceDescriptor loaded = await InvoicePdfProcessor.LoadFromPdfAsync("invoice.pdf");
Console.WriteLine(loaded.InvoiceNo);
```

## Prüfen

`EmbeddedInvoice` nimmt das XML Byte für Byte heraus. Dafür gibt es einen eigenen kleinen PDF-Leser, der für Dateien
von Fremden gemacht ist. Die Regeln stecken in den Paketen `EveryInvoice.Rules.Germany` und `EveryInvoice.Rules.FacturX`. Zusammen
decken sie jedes Profil ab, das eine ZUGFeRD- oder Factur-X-Datei angeben kann.

<!-- snippet: pdf-check -->
```csharp
EmbeddedInvoice embedded = EmbeddedInvoice.Extract(File.ReadAllBytes("invoice.pdf"));
Console.WriteLine($"Found {embedded.FileName}");

var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);
CheckResult result = checker.Check(new MemoryStream(embedded.Xml));
```

Auf der Kommandozeile geschieht das von selbst:

<!-- snippet: cli/pdf -->
```console
$ everyinvoice extract invoice.pdf invoice-from-pdf.xml
factur-x.xml written to invoice-from-pdf.xml
$ everyinvoice validate invoice.pdf
invoice.pdf
  PASSED the rules listed below
  Kind of document: EN16931 (CII)
  Rules run: XML Schema Cross Industry Invoice D16B; EN 16931 rules (CII) 1.3.16
```

Diese Datei hat das Profil EN 16931, deshalb haben die deutschen Regeln sie geprüft. Bei einem anderen Profil wie
EXTENDED nennt der Bericht die Regeln für ZUGFeRD / Factur-X.

Ein PDF kann mehrere XML-Dateien enthalten. Solche mit einem üblichen Namen wie `factur-x.xml` haben Vorrang. Bleiben
mehrere übrig, vergleicht `Extract` fünf Werte: Rechnungsnummer, Rechnungsdatum, Name des Verkäufers, Währung und
Gesamtbetrag mit Umsatzsteuer.

- **Alle fünf sind in jeder Datei gleich:** Es ist eine Rechnung in mehreren Formaten, etwa ZUGFeRD 1.0 neben ZUGFeRD 2.
  `Extract` zieht eine Datei mit Rechnungspositionen einer ohne vor, wie sie die Profile MINIMUM und BASIC WL liefern.
  Danach zählt das neueste Format. Dateiname und dann der Eintrag `AFRelationship` entscheiden nur, wenn die Dateien
  immer noch gleichauf liegen. In `Note` steht, welche Datei verwendet wurde und welche nicht. Geprüft wird nur die
  verwendete Datei, die anderen können also Fehler enthalten.
- **Ein Wert weicht ab, fehlt oder ist nicht lesbar:** `Extract` löst eine `InvalidDataException` aus, denn niemand kann
  sagen, welche Rechnung gemeint ist. Das gilt auch, wenn nichts eine der Dateien vor die andere stellt.

`InvoicePdfProcessor.LoadFromPdf` folgt derselben Regel.

Geprüft wird nur das XML. Ob das PDF dieselben Beträge zeigt wie das XML, prüft niemand. Weichen sie voneinander ab,
ist das für den Empfänger ein Problem. Beides sollte daher aus denselben Daten entstehen.

## PDF/A

ZUGFeRD und Factur-X verlangen PDF/A-3. Die geschriebene Datei ist als PDF/A-3b gekennzeichnet, und EveryInvoice ergänzt,
was zum angehängten XML gehört. Mängel des übergebenen PDF kann EveryInvoice nicht beheben. Dieses PDF sollte:

- alle Schriften eingebettet haben,
- kein Passwort haben,
- keine Skripte, Videos oder anderen Inhalte enthalten, die PDF/A verbietet.

EveryInvoice prüft das nicht. Mit dem freien Programm [veraPDF](https://verapdf.org/) lassen sich einige Dateien
stichprobenweise prüfen.

## Schriften unter Linux und in Containern

Die PDF-Bibliothek sucht unter Umständen nach Schriften des Betriebssystems. Kleine Container-Images haben keine. Dann
hilft ein Schriftpaket wie Liberation, dessen Schriften die gleichen Breiten haben wie Arial, Times New Roman und
Courier New:

```bash
apt-get install -y fonts-liberation
```
