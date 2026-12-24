# EveryInvoice

[Deutsch](README.de.md)

A free .NET library that reads, writes and checks electronic invoices: XRechnung, ZUGFeRD, Factur-X
and other invoices based on the European standard EN 16931.

It does two jobs. You can use either one alone.

- **Read and write.** EveryInvoice continues the open source packages ZUGFeRD-csharp and
  ZUGFeRD.PDF-csharp, whose support ended on 30 November 2026. Your code stays as it is.
- **Check.** EveryInvoice runs the official rule files, unchanged, in .NET. It needs no Java and no network,
  and it reports the official rule numbers and texts.

EveryInvoice is an early preview. The packages are not on nuget.org yet. Until they are, build them with
`dotnet pack` and use the folder `artifacts/packages` as a package source.

## Switch with one line

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
```

For PDF files, `ZUGFeRD.PDF-csharp` becomes `EveryInvoice.Pdf`. The namespaces are still
`s2industries.ZUGFeRD` and `s2industries.ZUGFeRD.PDF`. Some output differs on purpose, where 18.0.1
wrote files that the official rules reject. The [switching guide](docs/en/switch-from-zugferd-csharp.md)
covers this and the less simple cases.

## Check an invoice

In code, with the packages `EveryInvoice.Validation` and `EveryInvoice.Rules.Germany`:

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

This covers XRechnung and plain EN 16931 invoices. For ZUGFeRD and Factur-X, add the package
`EveryInvoice.Rules.FacturX` and give the checker both rule sets:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

On the command line, with the tool `EveryInvoice.Cli`, all of these are checked without further options:

<!-- snippet: cli/validate-rules -->
```console
$ everyinvoice validate no-reference.xml
no-reference.xml
  FAILED the rules listed below
  Kind of document: EN16931 XRechnung (UBL Invoice)
  Rule errors: 1
    BR-DE-15  [BR-DE-15] Das Element "Buyer reference" (BT-10) muss übermittelt werden.
      What to do: Add the buyer reference (BT-10). Public buyers in Germany give you a Leitweg-ID for this; for other buyers any reference they named will do.
      at line 2 /Invoice
  Rules run: XML Schema UBL Invoice 2.1; EN 16931 rules (UBL) 1.3.16; XRechnung rules (UBL) 2.6.0
```

The result keeps two things apart. A format error means the XML itself is built wrong. A rule error
means the XML is fine but its content breaks a business rule. More in
[Checking invoices](docs/en/checking-invoices.md).

## Read and write

<!-- snippet: load -->
```csharp
InvoiceDescriptor loaded = InvoiceDescriptor.Load("xrechnung-ubl.xml");

Console.WriteLine($"{loaded.InvoiceNo} from {loaded.Seller.Name}: {loaded.DuePayableAmount} {loaded.Currency}");
foreach (TradeLineItem line in loaded.TradeLineItems)
    Console.WriteLine($"{line.BilledQuantity} x {line.Name}");
```

<!-- snippet: save -->
```csharp
InvoiceDescriptor invoice = CreateInvoice();

// XRechnung, in one of its two XML formats
invoice.Save("xrechnung-ubl.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
invoice.Save("xrechnung-cii.xml", ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.CII);

// ZUGFeRD / Factur-X, profile EN 16931 (called Comfort here)
invoice.Save("factur-x.xml", ZUGFeRDVersion.Version23, Profile.Comfort);
```

[Getting started](docs/en/getting-started.md) shows how to build the invoice. For ZUGFeRD and Factur-X
as a PDF, see [PDF invoices](docs/en/pdf-invoices.md).

## Countries

| Country | What is checked | Rule files | Status |
| --- | --- | --- | --- |
| Germany | XRechnung 3.0.2 and plain EN 16931, in UBL and CII | included | Same verdict, rule numbers and places as the official Java validator on all 339 open test files we have. |
| Germany, France | ZUGFeRD 2.5.2 and 2.6 (Factur-X 1.09.2 and 1.10.0), all profiles from MINIMUM to EXTENDED | included | Same verdict and same findings as a Java reference on 2,600 files for each version. Most of them are open samples with mistakes put in by our tests. |
| Poland | KSeF FA(3): official schema and the documented file checks | included | Schema verdicts match a Java reference except for 4 of 40,048, which look like an error in the reference. The file checks have never been compared with KSeF. |
| France | FNFE-MPE rules for the reform | fetched | Same verdict as a Java reference on 4,135 files, again mostly changed samples. |
| Belgium | Peppol BIS Billing 3, and the older UBL.BE | Peppol: fetched. UBL.BE: you place them | Same verdict as a reference on 1,076 Peppol files in UBL for each version and on 1,047 UBL.BE files. Peppol files in CII have not been compared. |

A separate agent also tested the library on a hidden set of files and projects: [results](docs/hidden-test.md).
No country has been compared with the live system of a tax administration. Details are in [Countries and rules](docs/en/countries-and-rules.md).

## Packages

| Package | Contents | Licence |
| --- | --- | --- |
| `EveryInvoice` | Read and write invoices as XML | Apache-2.0 |
| `EveryInvoice.Pdf` | Read and write invoices in PDF files | Apache-2.0 |
| `EveryInvoice.Validation` | The checker, without rules | Apache-2.0 |
| `EveryInvoice.Rules.EN16931` | Official European rules, versions 1.3.16 and 1.3.17 | EUPL-1.2 |
| `EveryInvoice.Rules.Germany` | Official XRechnung rules, release of 31 August 2026 | Apache-2.0 |
| `EveryInvoice.Rules.FacturX` | Official rules of ZUGFeRD / Factur-X, versions 2.5.2 and 2.6 | Apache-2.0 |
| `EveryInvoice.Rules.Poland` | FA(3) format and checks | Apache-2.0, schemas MIT |
| `EveryInvoice.Rules.France` | Support for the French rules, without the files | Apache-2.0 |
| `EveryInvoice.Rules.Belgium` | Support for Peppol and UBL.BE, without the files | Apache-2.0 |
| `EveryInvoice.Cli` | The command `everyinvoice` | Apache-2.0, included rules as above |

Some rule files are not included because their publishers do not clearly allow others to pass them on.
This concerns Peppol, the French reform and UBL.BE. The French files, for example, name two different
licences: Apache-2.0 in the repository and EUPL in the files. For Peppol and France, `everyinvoice rules fetch`
downloads the files from the publisher to your computer and compares them with a known checksum. The files are then for your use.

## Limits

- A passed check means that the listed rules were run and none of them failed. It does not mean that
  an invoice is correct for tax or legal purposes, and it is not advice.
- The checker cannot know facts outside the file, for example whether a tax number exists or whether a
  platform will accept the invoice.
- EveryInvoice does not send or receive invoices.
- The German rules alone give no verdict on the ZUGFeRD profiles MINIMUM, BASIC WL, BASIC and EXTENDED.
  Add `EveryInvoice.Rules.FacturX` for them.
- EveryInvoice checks the XML in a PDF file. It does not check whether the PDF is valid PDF/A.

## Guides

- [Getting started](docs/en/getting-started.md)
- [Switch from ZUGFeRD-csharp](docs/en/switch-from-zugferd-csharp.md)
- [Checking invoices](docs/en/checking-invoices.md)
- [PDF invoices](docs/en/pdf-invoices.md)
- [Countries and rules](docs/en/countries-and-rules.md)
- [Updating the rules](docs/en/updating-rules.md)
- [Files from strangers](docs/en/hostile-files.md)
- [Releasing](docs/en/releasing.md), for the owner of the repository
- [Questions and answers](docs/en/faq.md)
- [Reporting a security problem](SECURITY.md)

## Origin

`EveryInvoice` and `EveryInvoice.Pdf` contain code by Stephan Stapel and the contributors of ZUGFeRD-csharp, used
under the Apache License 2.0. EveryInvoice is an independent continuation. It is not affiliated with,
endorsed by or supported by the original author. [NOTICE](NOTICE) has the details.
