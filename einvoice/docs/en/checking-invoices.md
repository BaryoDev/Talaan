# Checking invoices

[Deutsch](../de/checking-invoices.md) | [All guides](../../README.md#guides)

The checker works like the official German one. It looks at the profile the invoice declares, picks the
matching scenario, checks the XML format, and then runs the official business rules.

## The shortest way

<!-- snippet: check -->
```csharp
.
```

The packages are `Resibo.Validation` and a package with rules, here `Resibo.Rules.Germany`. `Check` takes
a stream or a string. Use the stream for files: then the encoding of the file is respected.

## Format errors and rule errors

**Format errors** say that the XML is not built as its schema demands: an unknown element, a wrong order,
a letter where a number belongs. They usually come from the program that wrote the file. As in the
official German checker, the business rules are not run in this case, so fix the format first.

**Rule errors** say that the XML is well built but the content breaks a rule: a missing Leitweg-ID, a sum
that does not add up, a VAT category without its reason.

There is a third case. When no loaded rule set knows the profile, there is **no verdict**. `Error` then
says so. If the general European rules fit the format, their findings are listed for information, marked
with `IsAdvisory`.

<!-- snippet: results -->
```csharp
.
```

## The result object

| Property of `CheckResult` | Meaning |
| --- | --- |
| `IsValid` | A scenario matched, the format is right and no finding is an error |
| `Scenario` | The kind of document that was recognised, for example `EN16931 XRechnung (CII)` |
| `SchemaValid` | The file passed the format check |
| `Findings` | Everything that was found, in the order of the official checker |
| `FormatErrors`, `RuleFindings` | The same findings, split in two |
| `RulesChecked` | The rules that were run, with their versions |
| `Error` | Why there is no verdict, or `null` |
| `ProfileId` | The profile the invoice declares (BT-24) |

| Property of `Finding` | Meaning |
| --- | --- |
| `RuleId` | Official rule number such as `BR-DE-15`. Format errors have `cvc-` codes |
| `Severity` | See below |
| `Message` | The official text. Its language is the language of the rule file |
| `Location`, `Line` | XPath and line in the XML, when known |
| `Hint`, `HintGerman` | Our own short explanation for common rules. Not official |
| `IsBlocking` | This finding alone is enough to fail |

Keep `RulesChecked` with your archive or log. "Passed" means little without the versions of the rules.

## Severities

| Severity | Invoice fails |
| --- | --- |
| `Information` | no |
| `Warning` | no |
| `Error` | yes |
| `Fatal` | yes |

The severity is the one the official German configuration uses, which can differ from the rule file
itself. A warning does not fail the invoice, but the receiver may still reject it.

## Choosing the rules

<!-- snippet: choose-rules -->
```csharp
.
```

You can also run your own Schematron rules, for example what a customer asks for in the order number. A
folder with `.sch` files is a rule set:

<!-- snippet: own-rules -->
```csharp
.
```

The file in that folder:

<!-- snippet: own-rule.sch -->
```xml
.
```

Such a rule set runs only your rules, without a format check. Run the official rules separately.

## Speed

Loading the rules takes much longer than a check. The rules are loaded when they are first used, so the
first invoice is slow and later ones are fast. Create one `InvoiceChecker` and keep it, for example as a
singleton. In a web application, check one sample invoice at start, so that the first user does not wait.

SPEED_EN

## Several threads

`InvoiceChecker` and `RuleSet` can be used from any number of threads at the same time. A `CheckResult`
does not change after you get it.

<!-- snippet: reuse -->
```csharp
.
```

The classes for reading and writing are different: do not change one `InvoiceDescriptor` from two threads.

## On the command line

A format error:

<!-- snippet: cli/validate-format -->
```console
.
```

Many files, with one line of JSON for each:

<!-- snippet: cli/batch -->
```console
.
```

The exit code is 0 when all files passed, 1 when at least one did not, and 2 when the command itself could
not run. `resibo --help` lists all options.
