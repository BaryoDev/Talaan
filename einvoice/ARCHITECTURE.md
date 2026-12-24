# Resibo (working name): architecture and contracts

A free .NET library that reads, writes and checks electronic invoices. Everything lives under
`einvoice/`, separate from the Talaan spreadsheet package, so it can move to its own repository.
Nothing here may be referenced from `src/Talaan`, and nothing outside `einvoice/` is changed.

## Packages

| Project | Contents | Licence | Dependencies |
|---|---|---|---|
| `src/Resibo` | Drop-in port of ZUGFeRD-csharp 18.0.1. Namespace stays `s2industries.ZUGFeRD`; assembly is `Resibo`. | Apache-2.0 | none |
| `src/Resibo.Pdf` | Drop-in port of ZUGFeRD.PDF-csharp. Namespace stays `s2industries.ZUGFeRD.PDF`. | Apache-2.0 | as the original |
| `src/Resibo.Validation` | XPath 2.0 engine, Schematron engine, XSD stage, scenarios, public API. No rule files inside. | Apache-2.0 | none |
| `src/Resibo.Rules.EN16931` | Unmodified official EN 16931 rule files as embedded data | EUPL-1.2 | Resibo.Validation |
| `src/Resibo.Rules.Germany` | Unmodified official XRechnung rule files | Apache-2.0 | Resibo.Rules.EN16931 |
| `src/Resibo.Cli` | dotnet tool `resibo` | Apache-2.0 | all |

One-line switch: `ZUGFeRD-csharp` -> `Resibo`, `ZUGFeRD.PDF-csharp` -> `Resibo.Pdf`.
Targets for Resibo and Resibo.Pdf: same as the originals. Validation: netstandard2.0 and net8.0.

## Main decision: run the official rules, do not rewrite them

The official rules are Schematron with XPath 2.0 expressions. .NET has no XPath 2.0. Rather than
re-typing about a thousand rules in C#, we implement the XPath 2.0 / Schematron subset the rule
files need, and execute the official files themselves. Yearly updates become a data change, and
rule ids and texts are the official ones by construction. Rule sets that may not be redistributed
(Peppol, France, Belgium, Poland unless their licence allows it) are fetched by the user with
`resibo rules fetch <country>` and never bundled.

## Internal seam between the engine and the pipeline (Resibo.Validation, all `internal`)

```csharp
namespace Resibo.Validation.Xdm;         // light, read-only, document-ordered node tree
internal sealed class XdmDocument { static XdmDocument Load(XmlReader reader); }

namespace Resibo.Validation.Schematron;
internal sealed class SchematronSchema {
    // 'open' resolves relative hrefs (includes) to streams
    static SchematronSchema Load(string href, Func<string, Stream> open, string? phase = null);
    SchematronReport Validate(XdmDocument document);   // thread-safe, schema is reusable
}
internal sealed class SchematronReport {
    IReadOnlyList<SchematronFinding> Findings { get; }  // document order as the official XSLT emits
    string? DynamicError { get; }                       // an XPath dynamic error aborts, as in Saxon
}
internal sealed record SchematronFinding(string? Id, string? Flag, string? Role, bool IsReport,
                                         string Location, string Message, string Test);
```

## Public validation API (Resibo.Validation)

```csharp
namespace Resibo.Validation;
public sealed class InvoiceChecker {
    public InvoiceChecker(params RuleSet[] ruleSets);          // e.g. GermanRules.Current
    public CheckResult Check(Stream xml);  public CheckResult Check(string xml);
}
public sealed class CheckResult {
    bool IsValid; string? Scenario; bool SchemaValid; IReadOnlyList<Finding> Findings;
    IReadOnlyList<RuleSetInfo> RulesChecked;   // names and versions: we never say "compliant"
    string? Error;
}
public sealed record Finding(string RuleId, Severity Severity, string Message, string? Location,
                             string Source, int? Line);
public enum Severity { Information, Warning, Error, Fatal }
```

## CLI contract (the hidden-set grader depends on it: do not change)

`resibo validate --batch <file-with-one-path-per-line> --out <results.jsonl> [--rules <dir>]`
one JSON object per input line:
`{"file","valid","scenario","schemaValid","findings":[{"id","severity":"fatal|error|warning|information","location","message"}],"error"}`

`resibo extract --batch <list> --out-dir <dir>` writes the XML embedded in each PDF
to `<dir>/<pdf file name>.xml`.

## Hostile input

Invoices come from strangers. No DTDs, no external entities, no network access while validating,
depth and size limits, no stack overflow on deep nesting, regex timeouts. `tests/Talaan.Tests/
XlsxSecurityTests.cs` shows the house style for testing this.

## Truthfulness

Never claim legal or tax compliance. Report which rules and versions were checked. A country
without a trustworthy reference check is labelled "unproven".

## Clean room rules

- Reused code: only ZUGFeRD-csharp (Apache-2.0, keep notices) and the official rule files.
- Never look at or copy from FactoorSharp, Klarfakt or Antiphon.
- A hidden test set exists, held by a separate agent in /var/lib/einv-sealed. Do not open that
  folder. Do not download the official test suites, their examples, or sample-invoice
  repositories. Use only `/home/user/einvoice-lab`.
