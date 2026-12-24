# Checking invoices

[Deutsch](../de/checking-invoices.md) | [All guides](../../README.md#guides)

The checker works like the official German one. It looks at the profile the invoice declares, picks the
matching scenario, checks the XML format, and then runs the official business rules.

## The shortest way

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

The packages are `EveryInvoice.Validation` and a package with rules, here `EveryInvoice.Rules.Germany`. `Check` takes
a stream or a string. Use the stream for files: then the encoding of the file is respected.

## ZUGFeRD and Factur-X

The German rules cover XRechnung and plain EN 16931 invoices. ZUGFeRD and Factur-X have more profiles, from
MINIMUM to EXTENDED. Add the package `EveryInvoice.Rules.FacturX` and give the checker both rule sets, the German
one first:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

The first rule set that knows the profile decides. [Countries and rules](countries-and-rules.md) lists which
one that is, and when the version of the ZUGFeRD rules changes.

## Format errors and rule errors

**Format errors** say that the XML is not built as its schema demands: an unknown element, a wrong order,
a letter where a number belongs. They usually come from the program that wrote the file. Fix them first. As
in the official German checker, the German business rules are not run in this case. The ZUGFeRD / Factur-X
rules are run anyway, so there you may see rule errors too, some of which only follow from the format error.

The ids and texts of format errors are not those of the official checker. Both use `cvc-` codes from the XML Schema
standard, but the official checker often lists two or three for one mistake where EveryInvoice lists one, or another
one. So do not compare `cvc-` ids between the two. What we compare with the official checker is whether a file
passes the format check, and we treat every difference as an error in EveryInvoice. The ids of rule errors are the official ones.

**Rule errors** say that the XML is well built but the content breaks a rule: a missing Leitweg-ID, a sum
that does not add up, a VAT category without its reason.

There is a third case. When no loaded rule set knows the profile, there is **no verdict**. `Error` then
says so. If the general European rules fit the format, their findings are listed for information, marked
with `IsAdvisory`.

There is also no verdict if the German rules are loaded and a comment or processing instruction splits a German
profile id, so that the official checker cannot choose its rules. That checker rejects such
a file. EveryInvoice then does not ask the rule sets that follow, because the ZUGFeRD / Factur-X rules read the id as a whole
and could pass the file. A checker with only `FacturXRules`, or `--ruleset facturx-2.5.2` on the command line, still
checks it with those rules.

<!-- snippet: results -->
```csharp
CheckResult result = checker.Check(xml);

if (result.IsValid)
{
    Console.WriteLine($"Passed as {result.Scenario}");
}
else if (result.Error is not null)
{
    // No verdict: not readable as XML, or no loaded rule set covers this kind of document.
    Console.WriteLine($"Not checked: {result.Error}");
}
else if (!result.SchemaValid)
{
    // Format errors. The file breaks the XML Schema. Fix these first.
    foreach (Finding f in result.FormatErrors)
        Console.WriteLine($"Line {f.Line}: {f.Message}");
}
else
{
    // Rule errors. The file is well built, but its content breaks a business rule.
    foreach (Finding f in result.RuleFindings.Where(f => f.IsBlocking))
        Console.WriteLine($"{f.RuleId}: {f.Message} ({f.Location})");
}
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
// The rules that apply on a day, here the day of the invoice
var byDate = new InvoiceChecker(GermanRules.ForDate(new DateTime(2027, 1, 15)));

// Several rule sets: for each invoice, the first one that knows its profile decides
var german = new InvoiceChecker(GermanRules.Current, En16931Rules.Current);

// Only the European base rules, for invoices that declare no national profile
var european = new InvoiceChecker(En16931Rules.Current);

foreach (RuleSet rules in GermanRules.All)
    Console.WriteLine($"{rules.Info}, from {rules.Info.ValidFrom:yyyy-MM-dd}: {rules.Info.Origin}");
```

You can also run your own Schematron rules, for example what a customer asks for in the order number. A
folder with `.sch` files is a rule set:

<!-- snippet: own-rules -->
```csharp
RuleSet ourRules = RuleSet.FromDirectory("our-rules");
CheckResult result = new InvoiceChecker(ourRules).Check(xml);
```

The file in that folder:

<!-- snippet: own-rule.sch -->
```xml
<schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
  <ns prefix="ubl" uri="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>
  <ns prefix="cac" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"/>
  <ns prefix="cbc" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"/>
  <pattern>
    <rule context="/ubl:Invoice">
      <assert id="OUR-1" flag="fatal" test="starts-with(cac:OrderReference/cbc:ID, 'PO-')">[OUR-1] The order number must start with PO-.</assert>
    </rule>
  </pattern>
</schema>
```

Such a rule set runs only your rules, without a format check. Run the official rules separately.

## Speed

Loading the rules takes much longer than a check. The rules are loaded when they are first used, so the
first invoice is slow and later ones are fast. Create one `InvoiceChecker` and keep it, for example as a
singleton. In a web application, check one sample invoice at start, so that the first user does not wait.

On a busy four-core build machine, the first check took about one second and each later check of an invoice with
one line about one millisecond. Large invoices take longer. Measure with your own files.

## Several threads

`InvoiceChecker` and `RuleSet` can be used from any number of threads at the same time. A `CheckResult`
does not change after you get it.

<!-- snippet: reuse -->
```csharp
// Loading the rules takes far longer than a check. Create one checker and keep it.
private static readonly InvoiceChecker Checker = new(GermanRules.Current);

public static IReadOnlyDictionary<string, bool> CheckMany(IEnumerable<string> files)
{
    var verdicts = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
    Parallel.ForEach(files, file =>
    {
        using FileStream stream = File.OpenRead(file);
        verdicts[file] = Checker.Check(stream).IsValid;
    });
    return verdicts;
}
```

The classes for reading and writing are different: do not change one `InvoiceDescriptor` from two threads.

## On the command line

A format error:

<!-- snippet: cli/validate-format -->
```console
$ everyinvoice validate bad-format.xml
bad-format.xml
  FAILED the format check
  Kind of document: EN16931 XRechnung (UBL Invoice)
  Format errors (the file does not follow its XML format): 1
    cvc-complex-type.2.4.a  Element 'IssuedOn' is not allowed at this place in 'Invoice'. Expected here: CopyIndicator, UUID, IssueDate.
      at line 6 /Invoice/IssuedOn
  The business rules were not run because of the format errors.
  Rules run: XML Schema UBL Invoice 2.1
```

Many files, with one line of JSON for each:

<!-- snippet: cli/batch -->
```console
$ everyinvoice validate --batch list.txt --out results.jsonl
$ cat results.jsonl
{"file":"invoice.xml","valid":true,"scenario":"EN16931 XRechnung (UBL Invoice)","schemaValid":true,"findings":[],"error":null}
{"file":"no-reference.xml","valid":false,"scenario":"EN16931 XRechnung (UBL Invoice)","schemaValid":true,"findings":[{"id":"BR-DE-15","severity":"fatal","location":"/Q{urn:oasis:names:specification:ubl:schema:xsd:Invoice-2}Invoice[1]","message":"[BR-DE-15] Das Element \"Buyer reference\" (BT-10) muss übermittelt werden."}],"error":null}
```

The exit code is 0 when all files passed, 1 when at least one did not, and 2 when the command itself could
not run. `everyinvoice --help` lists all options.
