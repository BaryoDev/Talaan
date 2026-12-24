# Getting started

[Deutsch](../de/getting-started.md) | [All guides](../../README.md#guides)

This page creates an invoice, saves it, reads it back and checks it.

## Install

```xml
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
<PackageReference Include="Resibo.Rules.Germany" Version="0.1.0-preview.1" />
```

`Resibo` reads and writes invoices. `Resibo.Rules.Germany` checks them and brings `Resibo.Validation` with
it. If you only need one of the two, install only that one.

`Resibo` runs on .NET 8 or later, .NET Framework 4.6.1 or later, and everything that supports
.NET Standard 2.0. `Resibo.Pdf` needs .NET Framework 4.6.2 on the older platform. The checker runs on
.NET 8 or later and everything that supports .NET Standard 2.0.

The packages are not on nuget.org yet. Build them in the folder `einvoice` and add
`artifacts/packages` as a package source:

```bash
for project in src/*/*.csproj; do dotnet pack "$project" -c Release; done
dotnet nuget add source "$PWD/artifacts/packages" --name resibo
```

## Create an invoice

The namespace is `s2industries.ZUGFeRD`, as in ZUGFeRD-csharp.

<!-- snippet: create -->
```csharp
.
```

You calculate the totals and the VAT breakdown yourself. The library writes what you give it. The check
below finds sums that do not add up.

## Save it

One invoice object can be saved in several formats.

<!-- snippet: save -->
```csharp
.
```

UBL and CII are the two XML languages that EN 16931 allows. XRechnung accepts both. ZUGFeRD and Factur-X
use CII.

Always pass the profile. Without it, `Save` writes the ZUGFeRD profile Basic, as ZUGFeRD-csharp does.

## Read an invoice

`Load` finds out by itself which format and version a file has.

<!-- snippet: load -->
```csharp
.
```

## Check it before you send it

<!-- snippet: check-descriptor -->
```csharp
.
```

`result.IsValid` says whether it passed, and `result.Findings` lists what was found. See
[Checking invoices](checking-invoices.md).

## Credit notes and corrected invoices

These are two kinds of document with their own type codes. German law uses the word *Gutschrift* for an
invoice that the customer writes, so choose the type by what the document does, not by its everyday name.

| Document | `InvoiceType` | Code |
| --- | --- | --- |
| Invoice | `Invoice` | 380 |
| Credit note (in German commercial usage: *kaufmännische Gutschrift*) | `CreditNote` | 381 |
| Corrected invoice (*Rechnungskorrektur*) | `Correction` | 384 |
| Self-billed invoice (*Gutschrift* in the sense of VAT law) | `SelfBilledInvoice` | 389 |

A corrected invoice names the invoice it corrects:

<!-- snippet: correct -->
```csharp
.
```

## On the command line

`Resibo.Cli` is a .NET tool.

```bash
dotnet tool install --global Resibo.Cli --version 0.1.0-preview.1
```

<!-- snippet: cli/validate -->
```console
.
```
