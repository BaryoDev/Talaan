# Switch from ZUGFeRD-csharp

[Deutsch](../de/switch-from-zugferd-csharp.md) | [All guides](../../README.md#guides)

`Resibo` replaces `ZUGFeRD-csharp` 18.0.1, and `Resibo.Pdf` replaces `ZUGFeRD.PDF-csharp` 18.0.1. All
public types, members, default values and enum numbers are the same. A test compares them with the
released packages for every target framework. In most projects one line changes.

## Change the package reference

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
```

Rebuild. The code stays as it is, including `using s2industries.ZUGFeRD;`. To go back, undo the change.

If you use a version before 18.0.1, first update to 18.0.1 and fix what the compiler reports. Then
switch.

## PDF package

```xml
<!-- before -->
<PackageReference Include="ZUGFeRD.PDF-csharp" Version="18.0.1" />
<!-- after -->
<PackageReference Include="Resibo.Pdf" Version="0.1.0-preview.1" />
```

`Resibo.Pdf` brings `Resibo` with it. If your project names both old packages, change both lines. The old
and the new package together do not compile, because they contain the same type names (error CS0433 or
CS0121).

## Central package management

With a `Directory.Packages.props`, the version is there and the project file has only the name. Change
both.

```xml
<!-- Directory.Packages.props -->
<PackageVersion Include="Resibo" Version="0.1.0-preview.1" />
```

```xml
<!-- the project file -->
<PackageReference Include="Resibo" />
```

## Another package still needs ZUGFeRD-csharp

This command shows who brings the old package in:

```bash
dotnet nuget why YourProject.csproj ZUGFeRD-csharp
```

If it is one of your own projects, switch that project too. If it is someone else's package, its compiled
code needs the old assembly at run time. Both can be loaded side by side, but your code must only see
one of them. Hide the old one from the compiler and keep it at run time:

```xml
<PackageReference Include="Resibo" Version="0.1.0-preview.1" />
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
| `Resibo`, `Resibo.Pdf` | `3ebf8c20c92a9a01` |

- Programs that were compiled against the old assembly must be compiled again. A binding redirect does not
  help, because it cannot change the name of an assembly.
- Remove binding redirects for `s2industries.ZUGFeRD` from `app.config` or `web.config`.
- `Resibo.Validation` and the rule packages are not signed. A signed program on .NET Framework cannot load
  them. On .NET 8 or later this does not matter.

## Assembly names in strings and scripts

The namespace is the same, but the file is now `Resibo.dll` instead of `s2industries.ZUGFeRD.dll`. The
compiler does not see names in strings. Search for `s2industries.ZUGFeRD` in:

- `Type.GetType("s2industries.ZUGFeRD.InvoiceDescriptor, s2industries.ZUGFeRD")` and `Assembly.Load`. The
  part after the comma becomes `Resibo`.
- Settings of serializers and dependency injection containers that store type names.
- Data that was saved with type names, for example JSON with `$type`.
- PowerShell scripts with `Add-Type -Path`, installers and lists of files to deploy.
- `clr-namespace:s2industries.ZUGFeRD;assembly=s2industries.ZUGFeRD` in XAML.

## Projects with packages.config

Uninstall the old package and install the new one in the NuGet window of Visual Studio, so that the
reference in the project file changes too.

## What is different in the output

Resibo writes the same XML as 18.0.1, except where 18.0.1 wrote files that the official schemas or rules
reject, or read values that are not in the file. Each change is listed with its reason in
[Differences from ZUGFeRD-csharp](../differences-from-zugferd-csharp.md). A test writes many invoices with
both packages and fails on any difference that is not on that list.

Before you go live, save a few of your own invoices with both versions and compare the files. If you have
tests that compare whole XML files, expect to update some of them.

## If something does not work

A difference that is not on the list is an error in Resibo. Please report it with a small piece of code.
Remove real names, bank details and tax numbers first.
