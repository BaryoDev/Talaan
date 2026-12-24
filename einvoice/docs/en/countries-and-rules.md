# Countries and rules

[Deutsch](../de/countries-and-rules.md) | [All guides](../../README.md#guides)

How well each country has been tested, with numbers, is in [Countries](../countries.md).

## From when are e-invoices mandatory?

These are the main dates for invoices between businesses in the same country. There are exceptions in every
country. Please check your own case with your tax adviser.

| Country | Main dates | Source |
| --- | --- | --- |
| Germany | Receive: since 1 January 2025. Send: from 1 January 2027 if turnover in the year before was above EUR 800,000, everyone else from 1 January 2028. | [§ 27 (38) UStG](https://www.gesetze-im-internet.de/ustg_1980/__27.html) |
| Belgium | Since 1 January 2026, normally through Peppol. | [einvoice.belgium.be](https://einvoice.belgium.be/en/article/when-e-invoicing-mandatory) |
| France | Receive: all since 1 September 2026. Send: large and mid-sized companies since 1 September 2026, small companies from 1 September 2027. | [economie.gouv.fr](https://www.economie.gouv.fr/tout-savoir-sur-la-facturation-electronique-pour-les-entreprises) |
| Poland | Receive through KSeF: since 1 February 2026. Send through KSeF: since 1 February 2026 above PLN 200 million sales in 2024, others since 1 April 2026, very small sellers (up to PLN 10,000 a month) from 1 January 2027. | Ministry of Finance: [scope](https://ksef.podatki.gov.pl/informacje-ogolne-ksef-20/zakres-obowiazkowego-ksef/), [stages](https://ksef.podatki.gov.pl/etapy-wdrozenia-ksef/) |

Last looked up on 24 December 2026.

## Which rules are here

| Rules | Version | In a package | Name for `--ruleset` |
| --- | --- | --- | --- |
| EN 16931 (CEN/TC 434) | 1.3.16, 1.3.17 | yes, EUPL-1.2 | `cen-1.3.16`, `cen-1.3.17` |
| XRechnung (KoSIT) | 3.0.2, release 2026-08-31, Schematron 2.6.0 | yes, Apache-2.0 | `xrechnung` |
| ZUGFeRD / Factur-X (FeRD, FNFE-MPE) | 2.5.2 / 1.09.2, 2.6 / 1.10.0 | yes, Apache-2.0 | `facturx-2.5.2`, `facturx-2.6` |
| KSeF FA(3) (Polish Ministry of Finance) | 1-0E | yes, MIT | `ksef-fa3` |
| Peppol BIS Billing 3 (OpenPeppol) | 3.0.22, 3.1.0 | no, fetch | `peppol-3.0.22`, `peppol-3.1.0` |
| French reform (FNFE-MPE) | 1.4.0.04 | no, fetched | `fr-ctc-1.4.0.04` |
| UBL.BE (software vendors, not official) | 1.31 | no, place by hand | `ubl.be-1.31` |

`everyinvoice rules list` shows this list with the state on your computer.

## Germany

`GermanRules.Current` holds the scenarios of the checker that KoSIT publishes: XRechnung with its
extension, and plain EN 16931 invoices, each in UBL and CII. It uses the version of the
European rules that the German release names, even when a newer one is out.

Peppol invoices and the ZUGFeRD profiles MINIMUM, BASIC WL, BASIC and EXTENDED are not part of it. They get
no verdict unless you add the rules for them.

## ZUGFeRD and Factur-X

ZUGFeRD and Factur-X are the same format under a German and a French name. The package
`EveryInvoice.Rules.FacturX` holds the rules for all five profiles. For German users this is the usual checker:

<!-- snippet: check-zugferd -->
```csharp
// XRechnung, plain EN 16931, and ZUGFeRD / Factur-X in every profile
var checker = new InvoiceChecker(GermanRules.Current, FacturXRules.Current);

using FileStream file = File.OpenRead("factur-x.xml");
CheckResult result = checker.Check(file);
Console.WriteLine($"{result.Scenario}: {(result.IsValid ? "passed" : "failed")}");
```

Which rules decide depends on the profile that the invoice declares:

| Profile | Decided by |
| --- | --- |
| MINIMUM, BASIC WL, BASIC, EXTENDED | `FacturXRules` |
| EN 16931 (called Comfort in the library) | `GermanRules`, because it stands first. A plain EN 16931 invoice declares the same profile |
| XRECHNUNG | `GermanRules` |

`FacturXRules.Current` is the version in force today by the clock of the computer: 2.5.2 since 1 September
2026, and 2.6 from 4 January 2027. It is chosen when you read the property. A program that runs for weeks
and keeps its checker stays on the old version, so create the checker again after such a day.
`FacturXRules.For(date)` takes the day from you, for example the invoice date.

A passed check does not say that a profile is enough for your purpose. MINIMUM and BASIC WL hold no invoice
lines, and the German finance ministry [does not accept them as e-invoices](https://www.bundesfinanzministerium.de/Content/DE/FAQ/e-rechnung.html).

## Rules that must be fetched

The publishers of these files do not clearly allow others to pass them on. Therefore they are in no
package. For Peppol the tool downloads them from the publisher, shows the terms and asks first:

```bash
everyinvoice rules fetch peppol-3.0.22
```

The files are saved only if their checksums are the known ones. They go to the folder `everyinvoice/rules` in
your local application data, or to the folder in the variable `EVERYINVOICE_RULES`. Do not put them into your own
packages or repositories unless the publisher allows it.

In code, name the folder:

<!-- snippet: fetched-rules -->
```csharp
string folder = Environment.GetEnvironmentVariable("EVERYINVOICE_RULES")!;
RuleSet peppol = BelgianRules.LoadPeppol(folder, "3.0.22");
var checker = new InvoiceChecker(GermanRules.Current, peppol);
```

The French files are downloaded the same way with `everyinvoice rules fetch fr`. UBL.BE has no download:
there the command tells where to get the files and where to put them. The folders are:

| Rules | Folder below the rules folder | In code |
| --- | --- | --- |
| French reform | `fr/UBL`, `fr/CII`, `fr/Factur-X` | `FrenchRules.Load(folder)` |
| UBL.BE | `be/ubl.be-1.31/GLOBALUBL.BE.sch` | `BelgianRules.LoadUblBe(folder)` |

## France

The rules for the reform come from FNFE-MPE, the French standards forum. Its statements on the licence
contradict each other. The [repository](https://github.com/fnfempe/France_RFE) says Apache-2.0. The files
themselves say EUPL 1.4.0, and there is no EUPL with that number. Until that is cleared up, you get the files from the
publisher yourself. Factur-X invoices outside the reform rules can be checked with `EveryInvoice.Rules.FacturX`.

## Belgium

Belgium has no national rule file. Invoices between companies normally use Peppol BIS Billing 3, whose rules
include checks for Belgian company numbers. Version 3.0.22 applies until 21 February 2027 and version 3.1.0
from 22 February 2027.

## Poland

Poland uses its own format, FA(3), and every invoice goes through the government system KSeF. The package
`EveryInvoice.Rules.Poland` reads, writes and checks FA(3) files and converts from and to the invoice model of
this library.

<!-- snippet: poland -->
```csharp
ToFa3Result conversion = Fa3Converter.ToFa3(invoice, new Fa3Options { SystemInfo = "My shop 1.0" });

// FA(3) and EN 16931 do not cover the same things. The notes say what was changed, assumed or left out.
foreach (Fa3Note note in conversion.Notes)
    Console.WriteLine(note);

using var xml = new MemoryStream();
conversion.Invoice.Save(xml);
xml.Position = 0;
CheckResult result = new InvoiceChecker(PolishRules.Fa3).Check(xml);
```

A passed check says nothing about the sums. KSeF does not verify calculations and does not reject an
invoice because of them, says the ministry's [handbook, part II](https://ksef.podatki.gov.pl/media/rronoxyt/podrecznik-ksef-20-cz-ii-wystawianie-i-otrzymywanie-faktur-w-ksef-06082026.pdf)
(August 2026, page 19). EveryInvoice reports no wrong sums for FA(3) either, so check them in your own program.

The package does not send anything to KSeF. KSeF makes checks of its own that cannot be repeated offline,
for example for duplicates and permissions.
