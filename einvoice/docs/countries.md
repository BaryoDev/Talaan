# Countries: what is checked and how sure we are

This page says for each country which rules Resibo runs, in which version, and what the result was compared with. A valid result means the file passed exactly these rules. It does not mean the invoice is legally or fiscally correct, or that a platform or an authority will accept it.

How to read the status:

- **Proven**: compared with the reference checker over many files, and every difference is explained.
- **Partly proven**: compared, but some part had no reference or was not compared.
- **Unproven**: written from the documentation and tested only with our own cases.

"Changed files" are open sample invoices with one or more random mistakes put in, or random files made from the schema.

Germany is described in the main documentation.

## Overview

| Country | Rule set | Rules | In the package | Status |
|---|---|---|---|---|
| Poland | `ksef-fa3` | FA(3) schema 1-0E | yes | proven, except one limit |
| Poland | `ksef-fa3` | KSeF file checks | yes | unproven |
| France | `fr-ctc-1.4.0.04` | FNFE-MPE rules 1.4.0.04, flow 2 | no | partly proven |
| France, Germany | `facturx-2.5.2`, `facturx-2.6` | Factur-X / ZUGFeRD, all profiles | no | partly proven |
| Belgium | `peppol-3.0.22`, `peppol-3.1.0` | Peppol BIS Billing 3 | no | comparison running |
| Belgium | `ubl.be-1.31` | GLOBALUBL.BE 1.31, third party | no | partly proven |

"No" means the publisher's licence is missing or unclear, so the rule files are not in our packages. They must be on your computer first. Pass their folder with `--rules`.

## Poland

**What is checked**

1. The official FA(3) schema 1-0E of the Ministry of Finance (MIT licence), unchanged and included.
2. The checks on the file itself that the ministry lists on its page "Weryfikacja faktury" of 9 April 2026: UTF-8 without byte order mark, XML 1.0, no processing instructions, no discouraged characters, size (1,000,000 bytes, or 3,000,000 with an attachment section), the check digit of each NIP (production only) and an issue date in the future (a warning).

That page names no check of the amounts, so Resibo has none. We could not open the ministry's website ksef.podatki.gov.pl from our build environment, so the KSeF handbook there has not been read.

**What it was compared with**

The schema result was compared with Xerces, the XML parser that comes with Java, in two runs of 20,024 files each. 40,044 of 40,048 results are the same. In the other 4, Xerces calls a repeated `BlokDanych` incomplete although the schema allows it. We take that for a bug in how Xerces counts, because it accepts the same files once the high limits are lifted.

Not compared: the limit of 50,000 corrected invoices in one file. Xerces needs minutes for it, so the reference ran without that limit.

The file checks were only tested with our own cases, never against KSeF.

**What KSeF decides and we cannot know**

Duplicates, permissions, whether attachments were announced and sent in the right way, session and encryption, limits agreed with a taxpayer, KSeF numbers, and the day the file arrives.

**Reading, writing and converting FA(3)**

`Fa3Invoice` reads and writes FA(3). `NotRead` lists what it does not cover: attachments, new means of transport and transport details. The 17 official samples lose nothing beyond that list; 13 are covered completely.

`Fa3Converter` converts to and from the normal invoice model. The two formats do not hold the same data, so every conversion comes with notes on what was left out, changed, assumed or is missing. Read them. For the way to FA(3), a test sets each of 478 properties and checks that it reaches the file or a note; 10 that mean nothing alone are listed as exceptions in the test. The way back has no such test.

## France

**What is checked**

The rules of FNFE-MPE for the French reform (XP Z12-012), version 1.4.0.04, flow 2. FNFE-MPE is the French standards forum, not the tax administration. For each invoice: the schema, the rules of its profile, then the BR-FR rules. Covered are EN 16931 and EXTENDED-CTC-FR in UBL and CII, and Factur-X BASIC WL and EXTENDED. Any other profile is rejected as not covered.

Not covered: life-cycle messages, e-reporting (flow 10), the rules the administration applies to platforms (flow 1), and the directory of recipients.

**Licence**

The repository says Apache-2.0, the file headers say EUPL. That is why the files are not included. For Factur-X 2.6 we found no licence statement at all.

**What it was compared with**

Xerces for the schema and Saxon with the compiled rule files (XSLT) that FNFE-MPE publishes. See the table under "Comparison numbers".

## Belgium

Belgium has no national rule file of its own that we know of. Belgian companies exchange invoices in Peppol BIS Billing 3, and those rules hold the check for Belgian company numbers (scheme 0208).

- `peppol-3.0.22` applies until 21 February 2027, `peppol-3.1.0` from 22 February 2027.
- `ubl.be-1.31` is for the older UBL.BE format. The rules come from software vendors, are not official and are not required by law. We do not know whether they are still maintained.

There is no official Belgian test set that we know of. OpenPeppol does not publish compiled rule files, so the reference for Peppol was compiled from its sources for our tests.

## Comparison numbers

"Same findings" means the same rules with the same severity, not only the same verdict.

France, first run (76 sample files or fewer for each profile, the rest changed files): 2,216 files, 238 of them valid. All 2,216 verdicts are the same, and 2,126 files have the same findings. In the other 90 files both reject the invoice. The longer run for all rule sets is not finished, so there are no numbers of our own for Factur-X, Peppol and UBL.BE yet.
