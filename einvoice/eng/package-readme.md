# EveryInvoice

Read, write and check electronic invoices in .NET: XRechnung, ZUGFeRD, Factur-X and EN 16931. The checker
runs the official rule files, unchanged, without Java and without network access.

| Package | Contents |
| --- | --- |
| EveryInvoice | Read and write invoices as XML. Replaces ZUGFeRD-csharp 18.0.1 |
| EveryInvoice.Pdf | The same for PDF files. Replaces ZUGFeRD.PDF-csharp 18.0.1 |
| EveryInvoice.Validation | The checker, without rules |
| EveryInvoice.Rules.EN16931 | Official European rules (EUPL-1.2) |
| EveryInvoice.Rules.Germany | Official XRechnung rules |
| EveryInvoice.Rules.FacturX | Official ZUGFeRD / Factur-X rules, all profiles |
| EveryInvoice.Rules.Poland | KSeF FA(3) |
| EveryInvoice.Rules.France, EveryInvoice.Rules.Belgium | Support for rules whose files are not included |
| EveryInvoice.Cli | The command `everyinvoice` |

```csharp
using EveryInvoice.Rules;
using EveryInvoice.Validation;

var checker = new InvoiceChecker(GermanRules.Current);
CheckResult result = checker.Check(File.ReadAllText("invoice.xml"));
```

For ZUGFeRD and Factur-X, use `new InvoiceChecker(GermanRules.Current, FacturXRules.Current)`.

A passed check means that the listed rules were run and none of them failed. It is not a statement about
tax or legal compliance.

Guides in English and German: https://github.com/BaryoDev/Talaan/tree/master/einvoice
