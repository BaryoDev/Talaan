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

Not graded yet.
