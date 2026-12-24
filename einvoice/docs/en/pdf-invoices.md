# PDF invoices

[Deutsch](../de/pdf-invoices.md) | [All guides](../../README.md#guides)

A ZUGFeRD or Factur-X invoice is a PDF file with the invoice data as XML inside. Reading and writing them
needs the package `EveryInvoice.Pdf`. Taking the XML out and checking it needs only `EveryInvoice.Validation`.

## Write

Your own program draws the PDF. EveryInvoice adds the XML and the metadata.

<!-- snippet: pdf-write -->
```csharp
InvoiceDescriptor invoice = InvoiceSamples.CreateInvoice();

// plain.pdf is the page people read. The XML is added to it.
await InvoicePdfProcessor.SaveToPdfAsync("invoice.pdf", ZUGFeRDVersion.Version23, Profile.Comfort,
    ZUGFeRDFormats.CII, "plain.pdf", invoice);
```

There are overloads for streams and without `async`. For ZUGFeRD and Factur-X always use CII. An XRechnung
for a public buyer is normally sent as XML and not in a PDF.

## Read

<!-- snippet: pdf-read -->
```csharp
InvoiceDescriptor loaded = await InvoicePdfProcessor.LoadFromPdfAsync("invoice.pdf");
Console.WriteLine(loaded.InvoiceNo);
```

## Check

`EmbeddedInvoice` takes the XML out, byte for byte. It has its own small PDF reader, made for files from
strangers. The packages with rules are `EveryInvoice.Rules.Germany` and `EveryInvoice.Rules.FacturX`. Together they cover
every profile a ZUGFeRD or Factur-X file can declare.

<!-- snippet: pdf-check -->
```csharp
EmbeddedInvoice embedded = EmbeddedInvoice.Extract(File.ReadAllBytes("invoice.pdf"));
Console.WriteLine($"Found {embedded.FileName}");

var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);
CheckResult result = checker.Check(new MemoryStream(embedded.Xml));
```

On the command line this happens by itself:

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

This file has the profile EN 16931, so the German rules checked it. With another profile, such as EXTENDED,
the report names the ZUGFeRD / Factur-X rules.

A PDF may hold several XML files. Those with a standard name such as `factur-x.xml` come first. If several are left,
`Extract` looks at five values: invoice number, issue date, name of the seller, currency and total with VAT.

- **All five are the same in every file:** it is one invoice in several formats, for example ZUGFeRD 1.0 beside
  ZUGFeRD 2. `Extract` prefers a file with invoice lines to one without, such as the profiles MINIMUM and BASIC WL.
  After that it takes the newest format. The file names and then the `AFRelationship` entry only decide if the files are
  still equal. `Note` says which file was used and which were not. Only the file that was used is checked, so the
  others may still have mistakes.
- **One value differs, is missing or cannot be read:** `Extract` raises an `InvalidDataException`, because nobody can
  say which invoice is meant. The same happens if nothing puts one file before the other.

`InvoicePdfProcessor.LoadFromPdf` follows the same rule.

Only the XML is checked. Nobody checks whether the PDF shows the same amounts as the XML. If they differ,
that is a problem for the receiver, so create both from the same data.

## PDF/A

ZUGFeRD and Factur-X ask for PDF/A-3. The written file is marked as PDF/A-3b, and EveryInvoice adds what belongs
to the attached XML. It cannot repair the PDF you pass in. Your PDF should:

- have all fonts embedded,
- have no password,
- contain no scripts, video or other content that PDF/A forbids.

EveryInvoice does not check this. Use [veraPDF](https://verapdf.org/), which is free, on a few of your files.

## Fonts on Linux and in containers

The PDF library may look for fonts of the operating system. Small container images have none. Install a font
package such as Liberation, which has the same widths as Arial, Times New Roman and Courier New:

```bash
apt-get install -y fonts-liberation
```
