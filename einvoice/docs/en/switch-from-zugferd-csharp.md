# Switch from ZUGFeRD-csharp

[Deutsch](../de/switch-from-zugferd-csharp.md) | [All guides](../../README.md#guides)

`EveryInvoice` replaces `ZUGFeRD-csharp` 18.0.1, and `EveryInvoice.Pdf` replaces `ZUGFeRD.PDF-csharp` 18.0.1. All
public types, members, default values and enum numbers are the same. A test compares them with the
released packages for every target framework. In most projects one line changes.

## Change the package reference

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
```

Rebuild. The code stays as it is, including `using s2industries.ZUGFeRD;`. To go back, undo the change.

If you use version 16 or 17, see [From version 16 or 17](#from-version-16-or-17).

## PDF package

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD.PDF-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="EveryInvoice.Pdf" Version="0.1.0-preview.1" />
```

`EveryInvoice.Pdf` brings `EveryInvoice` with it. If your project names both old packages, change both lines. The old
and the new package together do not compile, because they contain the same type names (error CS0433 or
CS0121).

## Central package management

With a `Directory.Packages.props`, the version is there and the project file has only the name. Change
both.

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="EveryInvoice" Version="0.1.0-preview.1" />
```

```xml
<!-- the project file -->
<PackageReference Include="EveryInvoice" />
```

## From version 16 or 17

`EveryInvoice` has the public members of 18.0.0 and 18.0.1. Many changes of 17.x and 18 are breaking, with `ZUGFeRD-csharp`
too. We compiled a call of every public member of 16.0.0 to 17.5.0 against `EveryInvoice`. You can switch directly.

These old members work again, with a compiler warning that names the new one:

- `AddTradeAllowanceCharge`, `AddSpecifiedTradeAllowanceCharge`, `GetTradeAllowanceCharges`,
  `GetSpecifiedTradeAllowanceCharges`
- `AddTradeLineItem` with the unit before the price (17.3 to 17.5). Without a price it throws an `ArgumentNullException`.
- `TradeLineItem.UnitQuantity`, `SetOrderReferencedDocument` with two values, `SetTotals` with `decimal?` as first value,
  `InvoiceValidator.Validate` and `ValidateAndPrint` without a version

The compiler reports the rest. An alias would be ambiguous there, or would let an incomplete invoice through:

| Until | Before | Now |
| --- | --- | --- |
| 17.2 | `SubjectCodes.Unknown`, `QuantityCodes.Unknown` and so on | `null`. Only `CurrencyCodes` and `InvoiceType` have `Unknown` |
| 17.2 | `CountryCodes c = party.Country;` and other codes that are now nullable | `CountryCodes? c = party.Country;` |
| 17.5 | `line.NetUnitPrice = price;` with a `decimal?` | `line.NetUnitPrice = price.Value;` |
| 17.2 | `AddTradeLineItem("Wood", "round", QuantityCodes.MTR, 1, null, 9.9m, 2)` by position, or without unit or price | `AddTradeLineItem("Wood", 9.9m, QuantityCodes.MTR, "round", 1, billedQuantity: 2)` |
| 17.2 | `AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT)` without category or with a `TaxCategoryCodes?` | `AddApplicableTradeTax(100m, 19m, 19m, TaxTypes.VAT, TaxCategoryCodes.S)` |
| 16.1 | `AddApplicableTradeTax(100m, 19m, TaxTypes.VAT)` without tax amount | as above, with the tax amount as third value |
| 17.4 | `AddTradeCharge(...)` with a `TaxCategoryCodes?` | pass a value, not `null` |
| 17.2 | type `TradeAllowanceCharge` | `AbstractTradeAllowanceCharge`, or `TradeAllowance` and `TradeCharge` |
| 17.4 | `line.AddTradeAllowance(..., chargePercentage: 5m, ...)` | `allowancePercentage: 5m` |
| 16.1 | `line.AddAdditionalReferencedDocument("4711", ReferenceTypeCodes.IV, date)` | `line.AddAdditionalReferencedDocument("4711", AdditionalReferencedDocumentTypeCode.ReferenceDocument, ReferenceTypeCodes.IV, date)` |
| 16.1 | `invoice.ReceivableSpecifiedTradeAccountingAccounts` | `invoice.GetReceivableSpecifiedTradeAccountingAccounts()` |
| 17.0 | `country.EnumToString()`, `country.FromString("DE")` | `country.ToString()`, `Enum.TryParse("DE", out CountryCodes country)`; only `1A` is `CountryCodes._1A` |
| 17.0 | `scheme.EnumToString()` of `GlobalIDSchemeIdentifiers` | the `EnumStringValue` attribute of the member |
| 17.4 | `PaymentMeansTypeCodes.CreditTransfer`, `DebitTransfer`, `NotDefined`, `AutomatedClearingHouseCredit`, `AutomatedClearingHouseDebit`, `ACH...` | `CreditTransferNonSEPA`, `DebitTransferNonSEPA`, `InstrumentNotDefined`, `AchCredit`, `AchDebit`, `Ach...` |
| 17.4 | `ElectronicAddressSchemeIdentifiers.EM`, `LeitwegID`, `GermanLeitwegID`, `AS`, `AU`, `AN`, `AQ` | `ElectronicMailSmtp`, `LeitwegId`, `LeitwegId` (0204 instead of 9958), `As2Exchange`, `FileTransferProtocol`, `OdetteFileTransferProtocol`, `X400AddressForMailText` |
| 17.2 | `AllowanceReasonCodes` with names such as `VolumeDiscount` | the names of the official list UNTDID 5189. Some old names stood for another code: `VolumeDiscount` was 100, special rebate |
| 17.2 | `InvoiceType.Cancellation`, `GlobalIDSchemeIdentifiers.ODETTE` | `ReversalOfDebit` (457), `Odette` |
| 16.1 | `QuantityCodes.HAR`, `KTM`, `D64`; `InvoiceType.CorrectionOld` | `H18`, `KMT`, `XOK`; `Correction` (384) |
| 17.5 | `TaxExemptionReasonCodes.VATEX_132_2`; withdrawn currencies such as `CurrencyCodes.DEM` or `HRK` | removed, they are in no current list |

Other members with a long name were renamed too. The code is in the `EnumStringValue` attribute of the new member.

The compiler does not see two changes:

- `Save(file)` without a version wrote ZUGFeRD 1.0 until 17.3. Since 17.4 it writes ZUGFeRD 2.3. Name the version.
- Until 17.2, `(int)InvoiceType.Invoice` was 380. Since 17.3, the number of a member is not its code, and numbers of other
  enums changed between versions too. If your database holds such numbers, convert them with the old version first. Store
  the code or the name.

## Another package still needs ZUGFeRD-csharp

This command shows who brings the old package in:

```bash
dotnet nuget why YourProject.csproj ZUGFeRD-csharp
```

If it is one of your own projects, switch that project too. If it is someone else's package, its compiled
code needs the old assembly at run time. Both can be loaded side by side, but your code must only see
one of them. Hide the old one from the compiler and keep it at run time:

```xml
<PackageReference Include="EveryInvoice" Version="0.1.0-preview.1" />
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" ExcludeAssets="compile" />
```

The two `InvoiceDescriptor` classes are then different types. You cannot pass an object from your code to
that package or back. Pass the XML instead.

## Strong names

Both libraries are signed, but not with the key of the original, which only its owner has.

| Assembly | Public key token |
| --- | --- |
| `s2industries.ZUGFeRD` (old) | `eae19aa9fbd2251d` |
| `s2industries.ZUGFeRD.PDF` (old) | `18b03107da61b096` |
| `EveryInvoice`, `EveryInvoice.Pdf` | `3ebf8c20c92a9a01` |

- Programs that were compiled against the old assembly must be compiled again. A binding redirect does not
  help, because it cannot change the name of an assembly.
- Remove binding redirects for `s2industries.ZUGFeRD` from `app.config` or `web.config`.
- `EveryInvoice.Validation` and the rule packages are not signed. A signed program on .NET Framework cannot load
  them. On .NET 8 or later this does not matter.

## Assembly names in strings and scripts

The namespace is the same, but the file is now `EveryInvoice.dll` instead of `s2industries.ZUGFeRD.dll`. The
compiler does not see names in strings. Search for `s2industries.ZUGFeRD` in:

- `Type.GetType("s2industries.ZUGFeRD.InvoiceDescriptor, s2industries.ZUGFeRD")` and `Assembly.Load`. The
  part after the comma becomes `EveryInvoice`.
- Settings of serializers and dependency injection containers that store type names.
- Data that was saved with type names, for example JSON with `$type`.
- PowerShell scripts with `Add-Type -Path`, installers and lists of files to deploy.
- `clr-namespace:s2industries.ZUGFeRD;assembly=s2industries.ZUGFeRD` in XAML.

## Projects with packages.config

Uninstall the old package and install the new one in the NuGet window of Visual Studio, so that the
reference in the project file changes too.

## What is different in the output

EveryInvoice writes the same XML as 18.0.1, except where 18.0.1 wrote files that the official schemas or rules
reject, or read values that are not in the file. Each change is listed with its reason in
[Differences from ZUGFeRD-csharp](../differences-from-zugferd-csharp.md). A test writes many invoices with
both packages and fails on any difference that is not on that list.

Before you go live, save a few of your own invoices with both versions and compare the files. If you have
tests that compare whole XML files, expect to update some of them.

## If something does not work

A difference that is not on the list is an error in EveryInvoice. Please report it with a small piece of code.
Remove real names, bank details and tax numbers first.
