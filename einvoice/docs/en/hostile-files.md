# Files from strangers

[Deutsch](../de/hostile-files.md) | [All guides](../../README.md#guides)

Anyone can send you an invoice file. EveryInvoice treats every file as if an attacker had written it.

## What the library does

- Files with a DTD are rejected. Entities are never expanded.
- Nothing in an invoice can make the library open another file or a network connection.
- Deep nesting ends in an error and not in a stack overflow.

| Limit | Checker | Reading with `InvoiceDescriptor.Load` |
| --- | --- | --- |
| Size of the XML | 200 MB | 512 MB |
| Nested elements | 256 levels | 256 levels |
| Elements, attributes and texts | 5 million | none of its own |
| One regular expression of a rule | 2 seconds | not used |
| Work for one rule file | a fixed number of steps | not used |

| Limit | `EmbeddedInvoice.Extract` |
| --- | --- |
| Size of the PDF | 500 MB |
| Size of the XML in it | 20 MB, or what you pass as `maxXmlBytes` |
| Work for reading the PDF | grows with the size of the file |

Except for `maxXmlBytes` these limits are fixed. They stop files that would bring the process down. They do not make every file
cheap to handle.

## What you should do

- **Set a smaller size limit.** Real invoices rarely have more than a few megabytes, with attachments
  perhaps 20. Reject larger files before you pass them on.
- **Limit how many checks run at the same time.** A check cannot be cancelled. If you need a hard time
  limit, run the checks in a separate process.
- **Use `EmbeddedInvoice` for PDF files you receive.** `InvoicePdfProcessor.LoadFromPdf` reads the PDF with
  PDFsharp, a general PDF library without these limits.
- **Look at `EmbeddedInvoice.Note`.** A PDF can hold one invoice in several formats. Only five values are compared, so
  the file that was not used may still name another bank account. Pay from the file that was checked.
- **Do not trust the content.** Texts, links, bank details and file names in an invoice come from the sender.
  Encode them when you show them. A passed check says nothing about who sent the invoice.

## Errors to expect

`InvoiceChecker.Check` does not throw for a bad invoice. A file that is not XML gives a result with
`IsValid = false` and a text in `Error`. Taking the XML out of a PDF does throw:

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

`InvoiceDescriptor.Load` throws different exceptions, as it did in ZUGFeRD-csharp. For files from strangers,
catch them all in one place:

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

## Report a problem

If a file uses far too much time or memory, please report it [privately](../../SECURITY.md).
