# Updating the rules

[Deutsch](../de/updating-rules.md) | [All guides](../../README.md#guides)

The official rules change about once or twice a year. In Resibo they are data, not code, so an update does not
change how your program calls the library.

## With a new package

Update `Resibo.Rules.Germany`, `Resibo.Rules.EN16931` and `Resibo.Rules.FacturX` as you update any other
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

The KoSIT download contains compiled rules (`.xsl`). Resibo needs their source. Unpack the
[XRechnung Schematron](https://github.com/itplr-kosit/xrechnung-schematron/releases) and the
[EN 16931 rules](https://github.com/ConnectingEurope/eInvoicing-EN16931/releases) of the versions named in the
release notes into the same folder. The report then names the rule files and not their versions, so note the
versions yourself.

```bash
resibo validate --rules ./xrechnung-new invoice.xml
```

Rule files are programs. Load only files that you trust.

## How the project notices new rules

A job in this repository compares the versions in `eng/rules-watch.json` with the releases of the publishers
every week. It opens an issue when there is something new. It does not change the rules by itself: a person or
an agent adds the files, and the tests compare the verdicts with the official Java checker before a release. ZUGFeRD /
Factur-X and UBL.BE have no public repository of the publisher to watch, so they are checked by hand.

## For maintainers

1. Put the unchanged files into a new folder below `rules` in `src/Resibo.Rules.Germany`,
   `src/Resibo.Rules.EN16931` or `src/Resibo.Rules.FacturX`. Do not overwrite a released version.
2. Add the release to `GermanRules`, `En16931Rules` or `FacturXRules`, with the day from which it applies.
3. Check `NOTICE.txt` and the licence of the new files.
4. Compare with the official checker, see `eng/oracle`.
5. Change the version in `eng/rules-watch.json` and the tables in the README and in
   [Countries and rules](countries-and-rules.md), in both languages. A new folder name for ZUGFeRD also goes
   into `eng/check-packages.py`.
