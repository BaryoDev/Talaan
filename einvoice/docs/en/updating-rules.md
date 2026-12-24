# Updating the rules

[Deutsch](../de/updating-rules.md) | [All guides](../../README.md#guides)

The official rules change about once or twice a year. In EveryInvoice they are data, not code, so an update does not
change how your program calls the library.

## With a new package

Update `EveryInvoice.Rules.Germany`, `EveryInvoice.Rules.EN16931` and `EveryInvoice.Rules.FacturX` as you update any other
package. A new package keeps older releases where they are still needed. `GermanRules.ForDate` picks the release for a day:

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

`GermanRules.Current` is the newest release in the package. It can change with a package update, also before the release
applies. If you need the same result every time, name the release, for example
`GermanRules.XRechnung_2026_08_31`.

`FacturXRules.Current` works differently: it is the version in force today. It can change from one day to the
next without a new package, next on 4 January 2027. `FacturXRules.For` takes a day, and
`FacturXRules.Version2_5_2` and `Version2_6` name a version.

## Without waiting for a package

`RuleSet.FromDirectory` and the option `--rules` run rule files from a folder.

- A folder with a `scenarios.xml` is run as that file says. This is the layout of the
  [KoSIT configuration](https://github.com/itplr-kosit/validator-configuration-xrechnung/releases).
- Any other folder must hold Schematron files (`.sch`).

The KoSIT download contains compiled rules (`.xsl`). EveryInvoice needs their source. Unpack the
[XRechnung Schematron](https://github.com/itplr-kosit/xrechnung-schematron/releases) and the
[EN 16931 rules](https://github.com/ConnectingEurope/eInvoicing-EN16931/releases) of the versions named in the
release notes into the same folder. The report then names the rule files and not their versions, so note the
versions yourself.

```bash
everyinvoice validate --rules ./xrechnung-new invoice.xml
```

Rule files are programs. Load only files that you trust.

## How the project notices new rules

A job in this repository looks every week whether the publishers have released something newer than the versions in
`eng/rules-watch.json`. For each set of rules with a new version it makes the change, runs the tests and opens one pull
request with the result. It never merges. A person reads the result and decides.

| Rules | What the job changes |
| --- | --- |
| EN 16931, XRechnung | Adds the new files next to the older versions, and makes them the current ones |
| Polish FA(3) schema | Replaces the files, because the address of the format stays the same |
| Peppol | Adds the address and the checksums. The files stay with the publisher, and the default does not change |
| French reform | Replaces the address and the checksums. The files stay with the publisher |
| ZUGFeRD and Factur-X | Nothing. The job opens an issue, see below |
| UBL.BE | Nothing. There is no public repository to watch |

If the job cannot make a change, for example because a publisher has moved a file or changed a licence, it says so in one
issue with the title "Rules: something to do by hand".

## For maintainers

### When the job opens a pull request

1. Read the result at the top. "All tests passed" or "Something failed".
2. Read the points under "Before you merge". They say what the script cannot decide, for example the day from which the rules
   apply.
3. Read the release notes of the publisher.
4. Close the pull request and open it again. This starts the normal build, which GitHub does not start for a job.
5. Compare with the official checker, see `eng/oracle`. The tests alone do not prove the same verdict for a new version.
6. Merge it, or close it. The job does not open a closed pull request again for the same version.
7. Make a release, see [Releasing](releasing.md).

If you change something, commit to the branch of the pull request. The job then leaves that branch alone.
If GitHub reports a conflict, for example after you merged another update, start **Rule updates** under **Actions** by hand. The job
then makes the change again on the current state.

### ZUGFeRD and Factur-X by hand

1. Get the new package from [ferd-net.de](https://www.ferd-net.de).
2. Read its licence and the day from which it applies.
3. Put the XML Schema and Schematron files, unchanged, into a new folder below `src/EveryInvoice.Rules.FacturX/rules`. The name is the
   ZUGFeRD version, an underscore and the Factur-X version, for example `2.6_1.10.0`. The folders inside are the same as there.
4. Do not add the example invoices or the specification.
5. Add the version to `FacturXRules.cs`, with the day.
6. Add the folder to `NOTICE.txt` and to `eng/check-packages.py`.
7. Add the checksums of the files to `tests/EveryInvoice.Validation.Tests/data/rule-files.sha256`.
8. Change the tables in both README files and in [Countries and rules](countries-and-rules.md), in both languages.
9. Add the folder name that the issue shows to `names` in `eng/rules-watch.json`. The job then closes the issue.
10. Run the tests and compare with the official checker, see `eng/oracle`.

### The same change on your own computer

`list` shows what is new. `apply` makes the change for one set. It changes nothing if it cannot finish.

```bash
python3 eng/rules-update.py list
python3 eng/rules-update.py apply xrechnung
```

The script finds the places by their text. If you rewrite one of them, the build fails and names it, and
`eng/rules-update.py` has to follow.
