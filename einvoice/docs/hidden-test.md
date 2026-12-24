# The hidden test

A separate agent chose test files and real projects before the library was finished. It builds nothing in this
repository, and it reports only totals, never file names or rule numbers. The builders do not see the set.

## What is in it

| Part | Amount |
|---|---|
| Official and publisher test files, first round (EN 16931, XRechnung, Peppol) | 441 files |
| ZUGFeRD / Factur-X, France, Belgium, Poland | 85 files |
| Sample invoices from public projects | 442 XML, 192 PDF |
| Altered or broken variants made by the grader, scored separately | 930 |
| Public projects that use the old package | 13, of which 11 count as hidden |

78 documents are left out of the score, because the open files hold the same content. In 11 comparisons the official
tool itself fails; they are left out too.

## Fingerprints

SHA-256 of the lists, recorded on 24 December 2026, before the first grade. They show later that nothing was swapped.

| List | SHA-256 |
|---|---|
| First round | `61ce185b2730e9f6571bec5984a578df422d24c32445a2c1035316753ffefb88` |
| Second round, all documents | `d4590761e17b77301d0d51615530c9d6734e98fd387b122c0009ffa1697367f5` |
| Real projects | `991fa95caafd8f4ec17395dbb6ddfed91242d17e8ea4e6ad2d024793f83fe17c` |

## Limits

- The files are public, and all agents work on one machine. The secrecy rests on rules, not on a technical barrier.
  Two project names were seen by accident. They are reported on a separate line.
- The grader ran an early build on the hidden files to test itself. Those results were not given to the builders.
- There are few official files outside Germany: only 13 hidden ones for France. The broken cases there are mostly the
  grader's own variants.
- An open file and a hidden file can describe the same business case in two formats.
- Three real projects are checked only in part.
- Not covered: French life-cycle and e-reporting messages, the Peppol envelope, PDF/A conformance, and for Poland the
  check digit of the tax number and the date checks.

## Result

### First grade, 24 December 2026, commit d8978bb

| Files | Result |
|---|---|
| Result stated in the official test | 1,787 of 1,787 |
| Same verdict, whole invoices | 2,089 of 2,089 |
| Same verdict, rule snippets | 2,152 of 2,152 |
| Same schema result | 3,943 of 3,943 |
| Same error rule numbers, same warning rule numbers | 3,943 of 3,943 each |
| Invoice taken out of a PDF | 175 of 175 |

Official files per group, all with the same verdict: EN 16931 78, Germany 56, Factur-X 43, Peppol 20, Poland 17, France 13,
Belgium 12. The rest are samples and variants.

Not scored: 11 cases where the official tool fails, 87 whose content is also among the open files, and 4 PDFs that hold
two invoices, which this build refuses.

| Real projects | Hidden | Name exposed |
|---|---|---|
| Compile after the switch | 9 of 11 | 1 of 2 |
| All their tests pass | 4 of 6 | 1 of 2 |
| Tests that pass | 1,290 of 1,293 | 374 of 453 |
| Outputs compared | 115 | 4 |
| ... identical | 101 | 0 |
| ... differ only as documented | 7 | 4 |
| ... differ in another way | 5 | 0 |
| ... missing, the project does not compile | 2 | 0 |

With ZUGFeRD-csharp 18.0.1 in place of our package, the same 3 projects do not compile, 1 of the 3 tests fails too, and
4 of the 5 other outputs differ too. Two failed tests and one output come from our package.

This build had a known mistake that the hidden files did not show: with a comment at one place inside the profile id
of an invoice, it could say "valid" where the official checker rejects. A generated file found it.

### Second grade, 24 December 2026, commit a173f0e (EveryInvoice 0.1.0-preview.1)

The same hidden set, on the build with that mistake fixed. The builders had seen the general kinds of problems from the
first grade, so this grade is somewhat weaker evidence than the first one.

| Files | Result |
|---|---|
| All rows of the first grade, except PDFs | the same numbers, everything matches |
| Invoice taken out of a PDF, now with the 4 PDFs that hold one invoice in two formats | 179 of 179 |
| New random variants | 846 of 846 with the same verdict and rule numbers |
| New files with unusual encodings and `xsi` attributes, compared with the official German checker | 360 of 360 |
| PDFs that `LoadFromPdf` loads | 161 of 179 |

For 54 more random variants the official tools gave no result. ZUGFeRD-csharp 18.0.1 fails on the same 18 PDFs: 16 use
an early, misspelled or pre-release format identifier, one has an encoding name that .NET does not know, and one cannot
be opened by the PDF library.

| Real projects | Hidden | Name exposed |
|---|---|---|
| Compile after the switch | 9 of 11 | 1 of 2 |
| All their tests pass | 4 of 6 | 1 of 2 |
| Tests that pass | 1,290 of 1,293 | 374 of 453 |
| Outputs compared | 115 | 4 |
| ... identical | 101 | 0 |
| ... differ only as documented | 8 | 4 |
| ... differ in another way | 4 | 0 |
| ... missing, the project does not compile | 2 | 0 |

The one output that moved to "documented" did so because the grader checks more exactly now, not because the library
changed.

With ZUGFeRD-csharp 18.0.1 the same 3 projects do not compile, and the 4 other outputs differ too. Only 2 failed tests
come from our package: one project uses a text as unknown that is now the name of a code, and one test sets a size limit
that our longer code lists exceed.
