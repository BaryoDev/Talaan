#!/usr/bin/env bash
# Checks the packages in artifacts/packages: their contents, and that they work in fresh projects.
# Usage: dotnet pack every project in src, then eng/check-packages.sh [folder with packages]
# Needs nuget.org for the packages that are not ours. Touches nothing outside a temporary folder.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
packages="$(cd "${1:-$root/artifacts/packages}" && pwd)"
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

echo "== contents"
python3 -I "$root/eng/check-packages.py" "$root/src" "$packages" "$version"

# Our packages only from the folder, all others only from nuget.org, and an own package cache:
# otherwise an older build with the same version would be used.
export NUGET_PACKAGES="$work/cache" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cat > "$work/nuget.config" <<XML
<configuration>
  <packageSources><clear /><add key="local" value="$packages" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="EveryInvoice*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML

# project <name> <framework> <output type> <items>
project() {
  mkdir -p "$work/$1"
  cat > "$work/$1/$1.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>$2</TargetFramework><OutputType>$3</OutputType><LangVersion>latest</LangVersion><RollForward>Major</RollForward></PropertyGroup>
  <ItemGroup>$4</ItemGroup>
</Project>
XML
}
reference() { echo "<PackageReference Include=\"$1\" Version=\"$2\" $3/>"; }
build() { dotnet build "$work/$1" -v quiet -clp:ErrorsOnly; }

echo "== a netstandard2.0 library that uses every library package, called by a net8.0 program"
every=""
for folder in "$root"/src/*/; do
  name="$(basename "$folder")"
  [ "$name" = EveryInvoice.Cli ] || every+="$(reference "$name" "$version" "")"
done
project Library netstandard2.0 Library "$every"
cat > "$work/Library/Invoices.cs" <<'CS'
using System;
using System.IO;
using EveryInvoice.Rules;
using EveryInvoice.Validation;
using s2industries.ZUGFeRD;
using s2industries.ZUGFeRD.PDF;

public static class Invoices
{
    public static CheckResult CreateAndCheck()
    {
        var invoice = InvoiceDescriptor.CreateInvoice("1", new DateTime(2027, 1, 2), CurrencyCodes.EUR);
        using var xml = new MemoryStream();
        invoice.Save(xml, ZUGFeRDVersion.Version23, Profile.XRechnung, ZUGFeRDFormats.UBL);
        xml.Position = 0;
        return new InvoiceChecker(GermanRules.Current).Check(xml);
    }

    static string CheckZugferd()
    {
        using var xml = new MemoryStream();
        InvoiceDescriptor.CreateInvoice("1", new DateTime(2027, 1, 2), CurrencyCodes.EUR).Save(xml, ZUGFeRDVersion.Version23, Profile.Extended);
        xml.Position = 0;
        var result = new InvoiceChecker(GermanRules.Current, FacturXRules.Current).Check(xml);
        return result.Scenario ?? throw new Exception("No rules for ZUGFeRD: " + result.Error);
    }

    public static string[] LoadAll() => new[]
    {
        typeof(InvoicePdfProcessor).Assembly.GetName().Name, PolishRules.Fa3.Id, En16931Rules.Current.Id, CheckZugferd(),
        typeof(FrenchRules).Assembly.GetName().Name, typeof(BelgianRules).Assembly.GetName().Name,
    };
}
CS
project Program net8.0 Exe '<ProjectReference Include="../Library/Library.csproj" />'
cat > "$work/Program/Program.cs" <<'CS'
var result = Invoices.CreateAndCheck();
System.Console.WriteLine($"{result.Scenario}: {result.Findings.Count} findings; {string.Join(", ", Invoices.LoadAll())}");
// The nearly empty invoice must be recognised and must fail: this proves that the rules are in the package.
return result.Scenario is not null && !result.IsValid && result.Findings.Count > 0 && result.Error is null ? 0 : 1;
CS
build Program
dotnet "$work/Program/bin/Debug/net8.0/Program.dll"

echo "== the same library packages directly in net8.0"
project Direct net8.0 Exe "$every"
cp "$work/Library/Invoices.cs" "$work/Program/Program.cs" "$work/Direct/"
build Direct
dotnet "$work/Direct/bin/Debug/net8.0/Direct.dll"

echo "== central package management"
project Central net8.0 Exe '<PackageReference Include="EveryInvoice" />'
cat > "$work/Central/Directory.Packages.props" <<XML
<Project>
  <PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>
  <ItemGroup><PackageVersion Include="EveryInvoice" Version="$version" /></ItemGroup>
</Project>
XML
echo 'System.Console.WriteLine(typeof(s2industries.ZUGFeRD.InvoiceDescriptor).Assembly.GetName());' > "$work/Central/Program.cs"
build Central
dotnet "$work/Central/bin/Debug/net8.0/Central.dll"

echo "== next to a library that still needs ZUGFeRD-csharp, as the switching guide describes"
project OldLibrary netstandard2.0 Library "$(reference ZUGFeRD-csharp 18.0.1 "")"
echo 'public static class OldLibrary { public static string Number() => s2industries.ZUGFeRD.InvoiceDescriptor.CreateInvoice("old", System.DateTime.Today, s2industries.ZUGFeRD.CurrencyCodes.EUR).InvoiceNo; }' > "$work/OldLibrary/Old.cs"
both='<ProjectReference Include="../OldLibrary/OldLibrary.csproj" />'"$(reference EveryInvoice "$version" "")"
use='System.Console.WriteLine(OldLibrary.Number() + " and " + s2industries.ZUGFeRD.InvoiceDescriptor.CreateInvoice("new", System.DateTime.Today, s2industries.ZUGFeRD.CurrencyCodes.EUR).InvoiceNo);'
project Conflict net8.0 Exe "$both"
echo "$use" > "$work/Conflict/Program.cs"
if output="$(build Conflict 2>&1)" || ! grep -qE "CS0433|CS0121" <<< "$output"; then
  echo "Expected the documented conflict of the two packages, but got: $output"; exit 1
fi
project SideBySide net8.0 Exe "$both$(reference ZUGFeRD-csharp 18.0.1 'ExcludeAssets="compile" ')"
echo "$use" > "$work/SideBySide/Program.cs"
build SideBySide
dotnet "$work/SideBySide/bin/Debug/net8.0/SideBySide.dll"

echo "== the command line tool"
(cd "$work" && dotnet tool install EveryInvoice.Cli --version "$version" --tool-path "$work/tools" --configfile "$work/nuget.config")
"$work/tools/everyinvoice" rules list > "$work/list.txt"
grep -q xrechnung "$work/list.txt"
echo '<Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>' > "$work/empty.xml"
code=0; "$work/tools/everyinvoice" validate "$work/empty.xml" || code=$?
[ "$code" = 1 ]

echo "OK: $(find "$packages" -name "*.$version.nupkg" | wc -l) packages of version $version"
