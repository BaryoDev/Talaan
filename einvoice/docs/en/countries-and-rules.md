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
| Poland | Send through KSeF: since 1 February 2026 above PLN 200 million sales in 2024, others since 1 April 2026, very small sellers (up to PLN 10,000 a month) from 1 January 2027. | [ksef.podatki.gov.pl](https://ksef.podatki.gov.pl/informacje-ogolne-ksef-20/zakres-obowiazkowego-ksef/), [gov.pl](https://www.gov.pl/web/kis/ostatni-etap-wdrozenia-ksef---zmiany-od-1-stycznia-2027-r) |

Last looked up on 24 December 2026.

## Which rules are here

| Rules | Version | In a package | Name for `--ruleset` |
| --- | --- | --- | --- |
| EN 16931 (CEN/TC 434) | 1.3.16, 1.3.17 | yes, EUPL-1.2 | `cen-1.3.16`, `cen-1.3.17` |
| XRechnung (KoSIT) | 3.0.2, release 2026-08-31, Schematron 2.6.0 | yes, Apache-2.0 | `xrechnung` |
| KSeF FA(3) (Polish Ministry of Finance) | 1-0E | yes, MIT | `ksef-fa3` |
| Peppol BIS Billing 3 (OpenPeppol) | 3.0.22, 3.1.0 | no, fetch | `peppol-3.0.22`, `peppol-3.1.0` |
| Factur-X / ZUGFeRD (FNFE-MPE, FeRD) | 1.09.2 / 2.5.2, 1.10.0 / 2.6 | no, place by hand | `facturx-2.5.2`, `facturx-2.6` |
| French reform (FNFE-MPE) | 1.4.0.04 | no, place by hand | `fr-ctc-1.4.0.04` |
| UBL.BE (software vendors, not official) | 1.31 | no, place by hand | `ubl.be-1.31` |

`resibo rules list` shows this list with the state on your computer.

## Germany

`GermanRules.Current` holds the scenarios of the checker that KoSIT publishes: XRechnung with its
extension, and plain EN 16931 invoices, each in UBL and CII. It uses the European rules in version 1.3.16,
because the German release names that version, although 1.3.17 is out.

Peppol invoices and the ZUGFeRD profiles Minimum, Basic WL, Basic and Extended are not part of it. They get
no verdict unless you add the rules for them.

## Rules that must be fetched

The publishers of these files do not clearly allow others to pass them on. Therefore they are in no
package. For Peppol the tool downloads them from the publisher, shows the terms and asks first:

```bash
resibo rules fetch peppol-3.0.22
```

The files are saved only if their checksums are the known ones. They go to the folder `resibo/rules` in
your local application data, or to the folder in the variable `RESIBO_RULES`. Do not put them into your own
packages or repositories unless the publisher allows it.

In code, name the folder:

<!-- snippet: fetched-rules -->
```csharp
string folder = Environment.GetEnvironmentVariable("RESIBO_RULES")!;
RuleSet peppol = BelgianRules.LoadPeppol(folder, "3.0.22");
var checker = new InvoiceChecker(GermanRules.Current, peppol);
```

For the others, `resibo rules fetch` with their name tells where to get the files and where to put them.
The folders are:

| Rules | Folder below the rules folder | In code |
| --- | --- | --- |
| French reform | `fr/UBL`, `fr/CII`, `fr/Factur-X` | `FrenchRules.Load(folder)` |
| Factur-X | `facturx/2.5.2_1.09.2` or `facturx/2.6_1.10.0`, each with `xsd` and `schematron` | `FrenchRules.LoadFacturX(folder, "2.5.2")` |
| UBL.BE | `be/ubl.be-1.31/GLOBALUBL.BE.sch` | `BelgianRules.LoadUblBe(folder)` |

## Belgium

Belgium has no national rule file. Invoices between companies normally use Peppol BIS Billing 3, whose rules
include checks for Belgian company numbers. Version 3.0.22 applies until 21 February 2027 and version 3.1.0
from 22 February 2027.

## Poland

Poland uses its own format, FA(3), and every invoice goes through the government system KSeF. The package
`Resibo.Rules.Poland` reads, writes and checks FA(3) files and converts from and to the invoice model of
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

The package does not send anything to KSeF. KSeF makes checks of its own that cannot be repeated offline,
for example for duplicates and permissions.
