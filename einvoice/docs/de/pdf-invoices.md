# PDF-Rechnungen

[English](../en/pdf-invoices.md) | [Alle Anleitungen](../../README.de.md#anleitungen)

Eine Rechnung nach ZUGFeRD oder Factur-X ist eine PDF-Datei, in der die Rechnungsdaten als XML stecken. Zum Lesen und
Schreiben dient das Paket `Resibo.Pdf`. Um das XML herauszunehmen und zu prüfen, genügt `Resibo.Validation`.

## Schreiben

Das PDF zeichnet das eigene Programm. Resibo fügt das XML und die Metadaten hinzu.

<!-- snippet: pdf-write -->
```csharp
.
```

Es gibt auch Überladungen für Streams und ohne `async`. Für ZUGFeRD und Factur-X ist immer CII zu verwenden. Eine
XRechnung an einen öffentlichen Auftraggeber wird üblicherweise als XML und nicht in einem PDF gesendet.

## Lesen

<!-- snippet: pdf-read -->
```csharp
.
```

## Prüfen

`EmbeddedInvoice` nimmt das XML Byte für Byte heraus. Dafür gibt es einen eigenen kleinen PDF-Leser, der für Dateien
von Fremden gemacht ist.

<!-- snippet: pdf-check -->
```csharp
.
```

Auf der Kommandozeile geschieht das von selbst:

<!-- snippet: cli/pdf -->
```console
.
```

Geprüft wird nur das XML. Ob das PDF dieselben Beträge zeigt wie das XML, prüft niemand. Weichen sie voneinander ab,
ist das für den Empfänger ein Problem. Beides sollte daher aus denselben Daten entstehen.

## PDF/A

ZUGFeRD und Factur-X verlangen PDF/A-3. Die geschriebene Datei ist als PDF/A-3b gekennzeichnet, und Resibo ergänzt,
was zum angehängten XML gehört. Mängel des übergebenen PDF kann Resibo nicht beheben. Dieses PDF sollte:

- alle Schriften eingebettet haben,
- kein Passwort haben,
- keine Skripte, Videos oder anderen Inhalte enthalten, die PDF/A verbietet.

Resibo prüft das nicht. Mit dem freien Programm [veraPDF](https://verapdf.org/) lassen sich einige Dateien
stichprobenweise prüfen.

## Schriften unter Linux und in Containern

Die PDF-Bibliothek sucht unter Umständen nach Schriften des Betriebssystems. Kleine Container-Images haben keine. Dann
hilft ein Schriftpaket wie Liberation, dessen Schriften die gleichen Breiten haben wie Arial, Times New Roman und
Courier New:

```bash
apt-get install -y fonts-liberation
```
