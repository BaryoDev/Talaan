#!/usr/bin/env bash
# Every official rule file against Saxon, on all open invoices plus mutants. One line per rule file, details in <out>.
# Saxon's answers stay in <out> and are used again, so after a change in the engine a second run is quick.
# Usage: suite.sh <out dir> [mutants per syntax=0] [seed=1] [only rule files matching this]
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
lab=${EVERYINVOICE_LAB:-/home/user/einvoice-lab}
out=$1 mutants=${2:-0} seed=${3:-1} only=${4:-.}
run() { dotnet "$here/bin/Release/net8.0/EveryInvoice.Differential.dll" "$@"; }
dotnet build "$here" -c Release -v q -nologo >&2
if [ ! -d "$out/open" ]; then run collect "$out/open" "$lab"/open/{en16931,xrechnung,peppol,fr,be,facturx} >&2; fi
for kind in ubl cii; do
  files=$out/open/$kind
  if [ "$mutants" -gt 0 ]; then
    files=$out/mutants-$seed/$kind
    [ -d "$files" ] || run mutate "$out/open/$kind" "$files" "$mutants" "$seed"
  fi
  find "$files" -name '*.xml' | sort > "$out/$kind.list"
done
r=$lab/rules x=$r/xrechnung/validator-configuration-2026-08-31/resources/xrechnung/3.0.2/xsl
check() { # kind sch xslt
  echo "$2" | grep -q "$only" || return 0
  local name; name=$(echo "${2#"$r"/}" | tr / _)
  local answers=$out/$name.$mutants-$seed.jsonl
  if [ ! -s "$answers" ]; then
    java -Xss8m -Xmx3g -cp "$lab/tools/saxon/*" "$here/SaxonOracle.java" svrl "$3" "$out/$1.list" "$answers.tmp" 2 2>/dev/null
    mv "$answers.tmp" "$answers"
  fi
  run compare "$2" "$answers" 1000000 > "$out/$name.txt" || true
  echo "${2#"$r"/}: $(grep ' files differ, ' "$out/$name.txt" | cut -d: -f2)"
}
for v in 1.3.16 1.3.17; do for k in ubl cii; do
  K=${k^^}
  check $k $r/en16931/$v/$k/schematron/preprocessed/EN16931-$K-validation-preprocessed.sch $r/en16931/$v/$k/xslt/EN16931-$K-validation.xslt
  check $k $r/en16931/$v/$k/schematron/EN16931-$K-validation.sch $r/en16931/$v/$k/xslt/EN16931-$K-validation.xslt
done; done
for k in ubl cii; do
  K=${k^^}
  check $k $r/xrechnung/schematron-2.6.0/schematron/$k/XRechnung-$K-validation.sch $x/XRechnung-$K-validation.xsl
  for v in 3.0.22 3.1.0; do for f in PEPPOL CEN; do check $k $r/peppol/$v/sch/$f-EN16931-$K.sch $r/peppol/$v/xslt/$f-EN16931-$K.xslt; done; done
done
for d in UBL/EN16931 UBL/EXTENDED-CTC-FR CII/EN16931 CII/EXTENDED-CTC-FR Factur-X/BASICWL Factur-X/EN16931 Factur-X/EXTENDED; do
  k=cii; [[ $d == UBL* ]] && k=ubl
  for s in $r/fr/$d/schematron/*.sch; do
    b=$(basename "$s" .sch)
    check $k "$s" "$r/fr/$d/2xslt/${b%-preprocessed}.xslt"
  done
done
for v in 2.6_1.10.0 2.5.2_1.09.2; do for s in $r/facturx/$v/schematron/*.sch; do check cii "$s" "$r/facturx/$v/xslt/$(basename "$s" .sch).xslt"; done; done
check ubl $r/be/ubl.be-1.31/GLOBALUBL.BE.sch $r/be/ubl.be-1.31/GLOBALUBL.BE.xslt
