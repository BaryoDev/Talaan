# Resibo

[Deutsch](README.de.md)

A free .NET library that reads, writes and checks electronic invoices: XRechnung, ZUGFeRD, Factur-X
and other invoices based on the European standard EN 16931.

It does two jobs. You can use either one alone.

- **Read and write.** Resibo continues the open source packages ZUGFeRD-csharp and
  ZUGFeRD.PDF-csharp, whose support ended on 30 November 2026. Your code stays as it is.
- **Check.** Resibo runs the official rule files, unchanged, in .NET. It needs no Java and no network,
  and it reports the official rule numbers and texts.

Resibo is an early preview. The packages are not on nuget.org yet. Until they are, build them with
`dotnet pack` and use the folder `artifacts/packages` as a package source.

## Switch with one line

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
```

For PDF files, `ZUGFeRD.PDF-csharp` becomes `Resibo.Pdf`. The namespaces are still
`s2industries.ZUGFeRD` and `s2industries.ZUGFeRD.PDF`. Some output differs on purpose, where 18.0.1
wrote files that the official rules reject. The [switching guide](docs/en/switch-from-zugferd-csharp.md)
covers this and the less simple cases.

## Check an invoice

In code, with the packages `Resibo.Validation` and `Resibo.Rules.Germany`:

<!-- snippet: check -->
```csharp
.
```

On the command line, with the tool `Resibo.Cli`:

<!-- snippet: cli/validate-rules -->
```console
.
```

The result keeps two things apart. A format error means the XML itself is built wrong. A rule error
means the XML is fine but its content breaks a business rule. More in
[Checking invoices](docs/en/checking-invoices.md).

## Read and write

<!-- snippet: load -->
```csharp
.
```

<!-- snippet: save -->
```csharp
.
```

[Getting started](docs/en/getting-started.md) shows how to build the invoice. For ZUGFeRD and Factur-X
as a PDF, see [PDF invoices](docs/en/pdf-invoices.md).

## Countries

| Country | What is checked | Rule files | Status |
| --- | --- | --- | --- |
| Germany | XRechnung 3.0.2 and plain EN 16931, in UBL and CII | included | Same verdict, rule numbers and places as the official Java validator on all 339 open test files we have. |
| Poland | KSeF FA(3): official schema and the documented file checks | included | Schema verdicts match a Java reference except for 4 of 40,048, which look like an error in the reference. The file checks have never been compared with KSeF. |
| France | FNFE-MPE rules for the reform, Factur-X profiles | you place them | Same verdict on the open files we have. On changed copies a few verdicts differ. |
| Belgium | Peppol BIS Billing 3, and the older UBL.BE | Peppol: fetched. UBL.BE: you place them | UBL.BE: same verdict on the open files we have. The Peppol comparison is still running. |

A test on a separate hidden set of files has not been run yet. No country has been compared with the
live system of a tax administration. Details are in [Countries and rules](docs/en/countries-and-rules.md).

## Packages

| Package | Contents | Licence |
| --- | --- | --- |
| `Resibo` | Read and write invoices as XML | Apache-2.0 |
| `Resibo.Pdf` | Read and write invoices in PDF files | Apache-2.0 |
| `Resibo.Validation` | The checker, without rules | Apache-2.0 |
| `Resibo.Rules.EN16931` | Official European rules, versions 1.3.16 and 1.3.17 | EUPL-1.2 |
| `Resibo.Rules.Germany` | Official XRechnung rules, release of 31 August 2026 | Apache-2.0 |
| `Resibo.Rules.Poland` | FA(3) format and checks | Apache-2.0, schemas MIT |
| `Resibo.Rules.France` | Support for the French rules, without the files | Apache-2.0 |
| `Resibo.Rules.Belgium` | Support for Peppol and UBL.BE, without the files | Apache-2.0 |
| `Resibo.Cli` | The command `resibo` | Apache-2.0, included rules as above |

Some rule files are not included because their publishers do not clearly allow others to pass them on.
This concerns Peppol, France and UBL.BE. For Peppol, `resibo rules fetch` downloads the files from the
publisher to your computer and compares them with a known checksum. The files are then for your use.

## Limits

- A passed check means that the listed rules were run and none of them failed. It does not mean that
  an invoice is correct for tax or legal purposes, and it is not advice.
- The checker cannot know facts outside the file, for example whether a tax number exists or whether a
  platform will accept the invoice.
- Resibo does not send or receive invoices.
- The ZUGFeRD profiles Minimum, Basic WL, Basic and Extended need the Factur-X rules, which are not
  included. The German rules alone give no verdict on them.
- Resibo checks the XML in a PDF file. It does not check whether the PDF is valid PDF/A.

## Guides

- [Getting started](docs/en/getting-started.md)
- [Switch from ZUGFeRD-csharp](docs/en/switch-from-zugferd-csharp.md)
- [Checking invoices](docs/en/checking-invoices.md)
- [PDF invoices](docs/en/pdf-invoices.md)
- [Countries and rules](docs/en/countries-and-rules.md)
- [Updating the rules](docs/en/updating-rules.md)
- [Files from strangers](docs/en/hostile-files.md)
- [Questions and answers](docs/en/faq.md)
- [Reporting a security problem](SECURITY.md)

## Origin

`Resibo` and `Resibo.Pdf` contain code by Stephan Stapel and the contributors of ZUGFeRD-csharp, used
under the Apache License 2.0. Resibo is an independent continuation. It is not affiliated with,
endorsed by or supported by the original author. [NOTICE](NOTICE) has the details.
