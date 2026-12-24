# EveryInvoice (working name): architecture and contracts

A free .NET library that reads, writes and checks electronic invoices. Everything lives under
`einvoice/`, separate from the Talaan spreadsheet package, so it can move to its own repository.
Nothing here may be referenced from `src/Talaan`, and nothing outside `einvoice/` is changed.

## Packages

| Project | Contents | Licence | Dependencies |
|---|---|---|---|
| `src/EveryInvoice` | Drop-in port of ZUGFeRD-csharp 18.0.1. Namespace stays `s2industries.ZUGFeRD`; assembly is `EveryInvoice`. | Apache-2.0 | none |
| `src/EveryInvoice.Pdf` | Drop-in port of ZUGFeRD.PDF-csharp. Namespace stays `s2industries.ZUGFeRD.PDF`. | Apache-2.0 | as the original |
| `src/EveryInvoice.Validation` | XPath 2.0 engine, Schematron engine, XSD stage, scenarios, public API. No rule files inside. | Apache-2.0 | none |
| `src/EveryInvoice.Rules.EN16931` | Unmodified official EN 16931 rule files as embedded data | EUPL-1.2 | EveryInvoice.Validation |
| `src/EveryInvoice.Rules.Germany` | Unmodified official XRechnung rule files | Apache-2.0 | EveryInvoice.Rules.EN16931 |
| `src/EveryInvoice.Cli` | dotnet tool `everyinvoice` | Apache-2.0 | all |

One-line switch: `ZUGFeRD-csharp` -> `EveryInvoice`, `ZUGFeRD.PDF-csharp` -> `EveryInvoice.Pdf`.
Targets for EveryInvoice and EveryInvoice.Pdf: same as the originals. Validation: netstandard2.0 and net8.0.

## Main decision: run the official rules, do not rewrite them

The official rules are Schematron with XPath 2.0 expressions. .NET has no XPath 2.0. Rather than
re-typing about a thousand rules in C#, we implement the XPath 2.0 / Schematron subset the rule
files need, and execute the official files themselves. Yearly updates become a data change, and
rule ids and texts are the official ones by construction. Rule sets that may not be redistributed
(Peppol, France, Belgium, Poland unless their licence allows it) are fetched by the user with
`everyinvoice rules fetch <country>` and never bundled.

## Internal seam between the engine and the pipeline (EveryInvoice.Validation, all `internal`)

```csharp
namespace EveryInvoice.Validation.Xdm;         // light, read-only, document-ordered node tree
internal sealed class XdmDocument { static XdmDocument Load(XmlReader reader); }

namespace EveryInvoice.Validation.Schematron;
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

## Public validation API (EveryInvoice.Validation)

```csharp
namespace EveryInvoice.Validation;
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

`everyinvoice validate --batch <file-with-one-path-per-line> --out <results.jsonl> [--rules <dir>]`
one JSON object per input line:
`{"file","valid","scenario","schemaValid","findings":[{"id","severity":"fatal|error|warning|information","location","message"}],"error"}`

Without options a batch runs the German rules as the official KoSIT checker runs them. `--rules <dir>` alone
reads a folder with a `scenarios.xml` (KoSIT style) or a folder of `.sch` files. The second form has
no format check and no scenarios: every rule file for the syntax of the document runs.

`--ruleset <name>` chooses rules by name. `--rules <dir>` then names the folder of local rule files,
laid out as `everyinvoice rules fetch` lays them out (`peppol/3.0.22/sch`, `facturx/2.5.2_1.09.2`, `fr`, `be`).
The Factur-X files come with everyinvoice; a folder that has its own is used instead.

| Name | Runs | `valid` means |
|---|---|---|
| `auto` (default of a batch) | German rules; plain Peppol invoices use Peppol 3.0.22 if it is there | as KoSIT decides |
| `by-profile` (default for single files) | `auto`, and ZUGFeRD / Factur-X profiles use their rules in force today | as KoSIT decides; for ZUGFeRD / Factur-X as below |
| `cen-1.3.16`, `cen-1.3.17`, `xrechnung` | those rules, chosen by the root element alone | format check passed, no fatal or error finding |
| `peppol-3.0.22`, `peppol-3.1.0` | CEN and Peppol rules of that release | the same |
| `facturx-2.5.2`, `facturx-2.6` | schema and rules of the declared profile | the same |
| `fr-ctc-1.4.0.04`, `ubl.be-1.31`, `ksef-fa3` | see `docs/countries.md` | the same |

With a named rule set the rules run even when the format check fails, and severities are those of the
rule files. Rule set names, the JSON fields and exit codes (0 all valid, 1 not all valid, 2 the command
could not run) do not change within a major version.

`everyinvoice extract --batch <list> --out-dir <dir>` writes the XML embedded in each PDF
to `<dir>/<pdf file name>.xml`.

## Known differences from the official tools

- Findings of the format check (ids `cvc-...`) are worded differently, may carry another `cvc-` id, and there
  may be more or fewer of them. Whether the check passes is compared with Xerces, see `eng/oracle`.
- When a rule meets a value it cannot compute with, Saxon reports an error for the whole rule file. This
  library may report the failed rule instead, because it evaluates variables only when needed. Both
  reject the document. Seen with damaged dates in the French BR-FR-03 rules.
- Locations follow the KoSIT style. CEN, Peppol and Factur-X files compiled with other tools write the
  same places in another notation.
- Asian multi-byte encodings (such as Shift_JIS, Big5, GB18030) and some Arabic, Thai and rare IBM code pages
  are not read; the official checker reads them. All ISO 8859 parts Java has except Thai, all Windows code pages from
  1250 to 1258, the common DOS and Mac pages, KOI8, UTF-16 and UTF-32 are treated as by the official checker.
- The KoSIT validator uses no scenario when two of its scenarios match, and rejects. This library does the same
  for the German rule set. It happens when a comment splits the profile id right after `urn:cen.eu:en16931:2017`.
- A CII invoice with the plain EN 16931 id and a comment inside that id has no KoSIT
  scenario. `auto` and `by-profile` reject it too and say why. The ZUGFeRD / Factur-X rules read the id as a whole
  and check it when they are asked for by name (`--ruleset facturx-...`).
- XML 1.1 files whose encoding has a name that only Java knows (such as cp1252) are rejected by both. The KoSIT
  validator does not always give the same reason: in some runs it names a scenario, in others none.
- A schema of your own may not use minInclusive or maxInclusive values with more than 28 digits:
  System.Xml refuses to load it. None of the official schemas does.

## Hostile input

Invoices come from strangers. No DTDs, no external entities, no network access while validating,
depth and size limits, no stack overflow on deep nesting, regex timeouts. `tests/Talaan.Tests/
XlsxSecurityTests.cs` shows the house style for testing this.

`InvoiceChecker.Check` never throws for bad content: the reason is in `CheckResult.Error`. Reading a PDF is
paid from a budget that grows with its size, so every kind of small file that causes much work is stopped by
the same check. `EmbeddedInvoice` and the loader in EveryInvoice.Pdf use one rule to choose the invoice in a PDF.

## Truthfulness

Never claim legal or tax compliance. Report which rules and versions were checked. A country
without a trustworthy reference check is labelled "unproven".

## Clean room rules

- Reused code: only ZUGFeRD-csharp (Apache-2.0, keep notices) and the official rule files.
- Never look at or copy from FactoorSharp, Klarfakt or Antiphon.
- A hidden test set exists, held by a separate agent in /var/lib/einv-sealed. Do not open that
  folder. Do not download the official test suites, their examples, or sample-invoice
  repositories. Use only `/home/user/einvoice-lab`.
