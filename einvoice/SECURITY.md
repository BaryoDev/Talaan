# Security

## Reporting

Please do not open a public issue. Use
[GitHub's private vulnerability reporting](https://github.com/BaryoDev/Talaan/security/advisories/new).
Expect an answer within a few days. This is a small project, so please allow time for a fix before you
publish details.

## What counts

Invoices come from strangers, so assume that every input file is written by an attacker. These are
security problems, and a small example file helps most:

- A file that makes the library use far more time or memory than its size explains.
- A file that ends the process, for example with a stack overflow.
- A file that makes the library open another file or a network connection.
- A file with a rule violation that is reported as passed, although the official checker rejects it.

An exception for a damaged file is expected. The guide [Files from strangers](docs/en/hostile-files.md)
lists the limits and the exceptions.

Rule files are different: they are programs, and you choose them. Load only rule files that you trust.

## Supported versions

Fixes go into the latest published version.
