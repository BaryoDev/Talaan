# Countries: what is checked and how sure we are

This page says for each country which rules EveryInvoice runs, in which version, and what the result was compared with. A valid result means the file passed exactly these rules. It does not mean the invoice is legally or fiscally correct, or that a platform or an authority will accept it.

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
| France, Germany | `facturx-2.5.2`, `facturx-2.6` | Factur-X / ZUGFeRD, all profiles | yes | partly proven |
| Belgium | `peppol-3.0.22`, `peppol-3.1.0` | Peppol BIS Billing 3 | no | partly proven |
| Belgium | `ubl.be-1.31` | GLOBALUBL.BE 1.31, third party | no | partly proven |

"No" means the publisher's licence is missing or unclear, so the rule files are not in our packages. They must be on your computer first. `everyinvoice rules fetch peppol-3.0.22` downloads the Peppol files and `everyinvoice rules fetch fr` the French ones. For UBL.BE the same command only says where the files come from and which folder they belong in.

## Poland

**What is checked**

1. The official FA(3) schema 1-0E of the Ministry of Finance (MIT licence), unchanged and included.
2. The checks on the file itself that the ministry lists on its page "Weryfikacja faktury" of 9 April 2026: UTF-8 without byte order mark, XML 1.0, no processing instructions, no discouraged characters, size (1,000,000 bytes, or 3,000,000 with an attachment section), the check digit of each NIP (production only) and an issue date in the future (a warning).

KSeF does not check the amounts. The ministry's handbook (part II, August 2026, page 19) says that KSeF does not verify calculations and does not reject an invoice because of them. So EveryInvoice reports no wrong sums for FA(3), and a valid result says nothing about them. The size limits and the rule on the issue date are in the handbook too (pages 14, 18, 68 and 69). The check digit of the NIP is only in the integrator page.

The issue date is a warning because it depends on the day you send the file: KSeF rejects a file that arrives before its issue date.

**What it was compared with**

The schema result was compared with Xerces, the XML parser that comes with Java, in two runs of 20,024 files each. 40,044 of 40,048 results are the same. In the other 4, Xerces calls a repeated `BlokDanych` incomplete although the schema allows it. We take that for a bug in how Xerces counts, because it accepts the same files once the high limits are lifted.

Not compared: the limit of 50,000 corrected invoices in one file. Xerces needs minutes for it, so the reference ran without that limit.

The file checks were only tested with our own cases, never against KSeF.

**What KSeF decides and we cannot know**

Duplicates, permissions, whether attachments were announced and sent in the right way, session and encryption, limits agreed with a taxpayer, KSeF numbers, and the day the file arrives.

**Reading, writing and converting FA(3)**

`Fa3Invoice` reads and writes FA(3). `NotRead` lists what it does not cover: attachments, new means of transport and transport details. The 17 official samples lose nothing beyond that list; 13 are covered completely.

`Fa3Converter` converts to and from the normal invoice model. The two formats do not hold the same data, so every conversion comes with notes on what was left out, changed, assumed or is missing. Read them. For the way to FA(3), a test sets each of 478 properties and checks that it reaches the file or a note; 10 that mean nothing alone are listed as exceptions in the test. For the way back, a test does the same with 272 properties and 15 listed exceptions. 2,000 random invoices, credit notes and corrections went to FA(3) and back with the same amounts.

FA(3) has kinds that EN 16931 does not have. A correction of an advance or final invoice (KOR_ZAL, KOR_ROZ) comes back as KOR, a simplified invoice (UPR) as VAT, and a final invoice (ROZ) as VAT unless it names its advance invoice. A note says so each time.

## France

**What is checked**

The rules of FNFE-MPE for the French reform (XP Z12-012), version 1.4.0.04, flow 2. FNFE-MPE is the French standards forum, not the tax administration. For each invoice: the schema, the rules of its profile, then the BR-FR rules. Covered are EN 16931 and EXTENDED-CTC-FR in UBL and CII, and Factur-X BASIC WL and EXTENDED. Any other profile is rejected as not covered.

Not covered: life-cycle messages, e-reporting (flow 10), the rules the administration applies to platforms (flow 1), and the directory of recipients.

**Licence**

The repository says Apache-2.0, but the headers of the rule files name the EUPL, most of them with a version 1.4.0 that the EUPL does not have. That is why the files are not included. The Factur-X rules of `facturx-2.5.2` and `facturx-2.6` are included: FeRD publishes them under Apache-2.0.

**What it was compared with**

Xerces for the schema and Saxon with the compiled rule files (XSLT) that FNFE-MPE publishes. See the table under "Comparison numbers".

## Belgium

Belgium has no national rule file of its own that we know of. Belgian companies exchange invoices in Peppol BIS Billing 3, and those rules hold the check for Belgian company numbers (scheme 0208).

- `peppol-3.0.22` applies until 21 February 2027, `peppol-3.1.0` from 22 February 2027.
- `ubl.be-1.31` is for the older UBL.BE format. The rules come from software vendors, are not official and are not required by law. We do not know whether they are still maintained.

There is no official Belgian test set that we know of. OpenPeppol does not publish compiled rule files, so the reference for Peppol was compiled from its sources for our tests.

## Comparison numbers

Each run took our open sample files plus 500 changed files for each kind of invoice, and ran the rules even when the schema had already failed. "Same findings" means the same rules, severities and messages, not only the same verdict.

| Rule set | Files | Valid | Same verdict | Same findings |
|---|---|---|---|---|
| `fr-ctc-1.4.0.04` | 4,135 | 318 | 4,135 | 4,007 |
| `facturx-2.5.2` | 2,600 | 650 | 2,600 | 2,600 |
| `facturx-2.6` | 2,600 | 660 | 2,600 | 2,600 |
| `ubl.be-1.31` | 1,047 | 132 | 1,047 | 1,047 |
| `peppol-3.0.22` (UBL) | 1,076 | 82 | 1,076 | 1,076 |
| `peppol-3.1.0` (UBL) | 1,076 | 62 | 1,076 | 1,076 |

In the other 128 French files both sides reject the invoice, but Saxon stops in the middle: the published rules turn part of a date into a number, and a broken date makes that fail. EveryInvoice reports the broken date and goes on, so it lists more findings. An earlier French run with 4,135 other files also had the same verdict for every file.

Why these sets are only partly proven:

- We have few open credit notes. Most were made from invoices by our test, and for the French EXTENDED-CTC-FR credit note none of the files is valid, so only rejections were compared there.
- Peppol invoices in CII were not part of these runs.
- The Peppol reference was compiled by us, not published by OpenPeppol.
- The changed files come from the samples we have. A rule that no sample comes near may never have fired.
