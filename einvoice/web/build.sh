#!/usr/bin/env bash
# Builds the try-it page into web/dist: static files with relative paths, nothing from a CDN
# except the Google Fonts stylesheet.
# WITHOUT_RULES=1 leaves our checker out, for the days when the engine does not compile yet.
# LIBRARY_COMMIT=HEAD builds the library as committed, not as it lies in the folder right now.
# Needs: dotnet 10, node 20 or newer. With java and the KoSIT validator present it also records
# the official Java verdict for every sample; otherwise it keeps the ones recorded before.
set -euo pipefail

readonly name="${PRODUCT_NAME:-EveryInvoice}"       # the only place the page gets its product name from
web="$(cd "$(dirname "$0")" && pwd)"
lab="${EINVOICE_LAB:-/home/user/einvoice-lab}"
config="$lab/rules/xrechnung/validator-configuration-2026-08-31"
validator="$lab/tools/validator/validator-1.6.3-standalone.jar"
work="$web/obj"
dist="$work/dist"                     # moved to web/dist at the end, so a failed build changes nothing
modules="$web/node_modules"

[ -d "$modules/saxon-js" ] || (cd "$web" && npm ci --no-audit --no-fund)
mkdir -p "$work/rules"
rm -rf "$dist"; mkdir -p "$dist/lib" "$dist/official" "$dist/samples" "$dist/dotnet"

echo "== our library, to WebAssembly"
# A copy, so that this build never touches the bin and obj folders of the real projects.
rm -rf "$work/stage/wasm" "$work/stage/pdf-sample"; mkdir -p "$work/stage"
if [ -d "$work/stage/src" ]; then (cd "$work/stage/src" && find . -type f -not -path '*/bin/*' -not -path '*/obj/*' -delete); fi
if [ -n "${LIBRARY_COMMIT:-}" ]; then
  git -C "$web/.." archive "$LIBRARY_COMMIT" src eng Directory.Build.props NOTICE | tar -C "$work/stage" -xf -
else
  tar -C "$web/.." --exclude=bin --exclude=obj --exclude=oracle -cf - src eng Directory.Build.props NOTICE | tar -C "$work/stage" -xf -
fi
# The page only runs the German rules, which use version 1.3.16 of the European ones.
rm -rf "$work"/stage/src/EveryInvoice.Rules.EN16931/rules/1.3.17
# The German rules check the ZUGFeRD profile EN 16931, so the ZUGFeRD files for it are never used here.
rm -rf "$work"/stage/src/EveryInvoice.Rules.FacturX/rules/*/{xsd/en16931,schematron/FACTUR-X_EN16931*}
rm -f "$work"/stage/src/*/obj/rules.zip
cp -r "$web/src/wasm" "$work/stage/wasm"
dotnet publish "$work/stage/wasm" -c Release -p:LibraryRoot="$work/stage/src" $([ -z "${WITHOUT_RULES:-}" ] || echo -p:WithRules=false) -o "$work/publish" -v quiet -nologo -clp:ErrorsOnly
cp "$work"/publish/wwwroot/_framework/*.{js,wasm} "$dist/dotnet/"

cp -r "$web/src/pdf-sample" "$work/stage/"
dotnet run --project "$work/stage/pdf-sample" -p:LibraryRoot="$work/stage/src" -v quiet -- "$dist/samples/factur-x.json" 2>&1 | grep -v warning

echo "== official rule files"
compile() {  # <rule file>, sets sef to the compiled file, which is kept for the next build
  local file; file="$(basename "$1")"
  sef="$work/rules/${file%.*}.$(sha256sum "$1" | cut -c1-16).sef.json"
  [ -f "$sef" ] && return
  # The compiled file remembers where its source was, so compile from a neutral place.
  local neutral="${TMPDIR:-/tmp}/official-rules"; mkdir -p "$neutral"
  # The xslt3 2.7 compiler takes the result of round() for a decimal number when it is divided by
  # xs:decimal(100), and SaxonJS then breaks off. Divided by 100 it is right. Both mean the same in
  # XPath. Only the ZUGFeRD EXTENDED rules break off, so only they are changed; test/ZugferdReport.java compares the
  # outcome with Saxon for Java and the untouched files.
  cp "$1" "$neutral/$file"
  [[ "$file" != FACTUR-X_EXTENDED* ]] || sed -i 's/ \* xs:decimal(100)) div xs:decimal(100)/ * xs:decimal(100)) div 100/g' "$neutral/$file"
  node "$modules/xslt3/xslt3.js" -xsl:"$neutral/$file" -export:"$sef" -nogo -relocate:on
}
for xsl in "$config"/resources/*/*/xsl/*.xsl; do
  compile "$xsl"
  node "$web/src/build/pack-rules.cjs" "$sef" "$dist/official/$(basename "$xsl" .xsl).json"
done
node "$web/src/build/schemas.cjs" "$config/resources" cii/16b/xsd "$dist/official/schema-cii.json"
node "$web/src/build/schemas.cjs" "$config/resources" ubl/2.1/xsd "$dist/official/schema-ubl.json" UBL-Invoice-2.1.xsd UBL-CreditNote-2.1.xsd
node "$web/src/build/scenarios.cjs" "$config" "$modules" "$dist/official/scenarios.json"
node "$web/src/build/poland.cjs" "$web/../src/EveryInvoice.Rules.Poland/Schemas" "$dist/official"
rm -rf "$work/zugferd"; mkdir -p "$work/zugferd"
while read -r xsl target; do compile "$xsl"; cp "$sef" "$work/zugferd/$target.sef.json"; done < <(node "$web/src/build/zugferd.cjs" "$lab/rules/facturx" "$dist/official" --list)
node "$web/src/build/zugferd.cjs" "$lab/rules/facturx" "$dist/official" "$work/zugferd"

echo "== page"
cp "$web/src/lib"/*.js "$dist/lib/"
cp "$modules/saxon-js/SaxonJS2N.js" "$dist/lib/"
NODE_PATH="$modules" "$modules/.bin/esbuild" "$web/src/build/schema-check-entry.mjs" --bundle --format=esm \
  --platform=browser --external:module --external:node:module --minify --log-level=error --legal-comments=inline --outfile="$dist/lib/schema-check.js"
cp "$web/src/page"/* "$dist/"
cp "$web/src/samples"/* "$dist/samples/"
node "$web/src/build/licences.cjs" "$modules" "$config" "$dist/licences.txt"

echo "== official Java verdict for the samples"
if command -v java >/dev/null && [ -f "$validator" ]; then
  rm -rf "$work/reports"; mkdir -p "$work/reports"
  # The exit code only says that some samples are rejected, which is their purpose.
  java -jar "$validator" -s "$config/scenarios.xml" -r "$config" -o "$work/reports" "$dist"/samples/*.xml >"$work/java.log" 2>&1 || true
  node "$web/src/build/recorded.cjs" "$work/reports" "$web/src/samples/samples.json" "$web/src/samples/recorded.json" 1.6.3
  cp "$web/src/samples/recorded.json" "$dist/samples/"
fi

sed -i "s/{{NAME}}/$name/g" "$dist"/*.html "$dist"/*.json "$dist"/*.js "$dist/licences.txt"
# Sizes let the page show loading progress in bytes, whatever the host says about them.
(cd "$dist" && find dotnet lib official -type f -printf '%p %s\n' | sort | node -e '
  const lines = require("fs").readFileSync(0, "utf8").trim().split("\n").map((line) => line.split(" "));
  console.log(JSON.stringify(Object.fromEntries(lines.map(([name, size]) => [name, +size])), null, 1));') > "$dist/sizes.json"
rm -rf "$web/dist"; mv "$dist" "$web/dist"; dist="$web/dist"
echo "== $(find "$dist" -type f | wc -l) files, $(du -sh "$dist" | cut -f1); largest: $(ls -S "$dist"/*/* | head -1 | xargs du -h | cut -f1)"
