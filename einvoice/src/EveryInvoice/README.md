# EveryInvoice and EveryInvoice.Pdf

Read and write ZUGFeRD, Factur-X and XRechnung invoices in .NET, as XML or embedded in a PDF.

These packages continue the open source packages `ZUGFeRD-csharp` and `ZUGFeRD.PDF-csharp`, whose
support ended on 30 November 2026. EveryInvoice is an independent continuation. It is not affiliated with
the original author.

## Switching

Change the package reference. The code stays as it is: the namespaces are still
`s2industries.ZUGFeRD` and `s2industries.ZUGFeRD.PDF`.

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
```

The output is the same, except where 18.0.1 wrote files that the official schemas or rules reject.
Each of these changes is listed in `docs/differences-from-zugferd-csharp.md` in the repository.

`ZUGFeRD.PDF-csharp` becomes `EveryInvoice.Pdf` in the same way. Do not reference the old and the new
package in one project: both contain the same type names.

## Example

```csharp
using s2industries.ZUGFeRD;

InvoiceDescriptor invoice = InvoiceDescriptor.Load("invoice.xml");
invoice.Save("copy.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
```

Licence: Apache-2.0. See `NOTICE` for the origin of the code.
