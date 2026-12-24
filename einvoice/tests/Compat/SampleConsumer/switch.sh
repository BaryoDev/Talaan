#!/bin/bash
# Builds this program with ZUGFeRD-csharp 18.0.1 and, with one changed line, with our package. Both must write the same xml.
# Needs the packages in artifacts/packages: dotnet pack -c Release einvoice/src/EveryInvoice.Pdf (and src/EveryInvoice).
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
package="$(ls -t "$root"/artifacts/packages/EveryInvoice.Pdf.*.nupkg | head -1)"
version="$(basename "$package" .nupkg)"; version="${version#EveryInvoice.Pdf.}"

for variant in old new; do
  mkdir "$work/$variant"
  cp "$here/Program.cs" "$here/SampleConsumer.csproj" "$work/$variant"
  sed "s|../../../artifacts/packages|$root/artifacts/packages|" "$here/nuget.config" > "$work/$variant/nuget.config"
done
sed -i "s|<PackageReference .*|<PackageReference Include=\"EveryInvoice.Pdf\" Version=\"$version\" />|" "$work/new/SampleConsumer.csproj"
diff "$work/old/SampleConsumer.csproj" "$work/new/SampleConsumer.csproj" || true
[ "$(diff "$work/old/SampleConsumer.csproj" "$work/new/SampleConsumer.csproj" | grep -c '^>')" = 1 ]

for variant in old new; do
  # Its own package folder, or a rebuilt package with the same version would come from the cache.
  export NUGET_PACKAGES="$work/packages"
  dotnet build "$work/$variant" -c Release --nologo -v q
  dotnet "$work/$variant/bin/Release/net8.0/SampleConsumer.dll" "$root/tests/EveryInvoice.Pdf.Tests/dummy.pdf" "$work/$variant/out"
done
cmp "$work/old/out/cii.xml" "$work/new/out/cii.xml"
cmp "$work/old/out/ubl.xml" "$work/new/out/ubl.xml"
echo "OK: one changed line, same xml"
