#!/usr/bin/env bash
# Compares the engine on a Schematron file with Saxon on the compiled XSLT, over invoices and broken variants of them.
# Usage: compare.sh <rules.sch> <rules.xslt> <dir with xml files> [mutants=0] [seed=1] [max shown=20]
# KEEP=<dir> keeps the mutants there.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
lab=${EVERYINVOICE_LAB:-/home/user/einvoice-lab}
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
run() { dotnet "$here/bin/Release/net8.0/EveryInvoice.Differential.dll" "$@"; }
[ -n "${NO_BUILD:-}" ] || dotnet build "$here" -c Release -v q -nologo >&2
if [ "${4:-0}" -gt 0 ]; then
  files=${KEEP:-$tmp/mutants}
  run mutate "$3" "$files" "$4" "${5:-1}"
else
  files=$3
fi
find "$files" -name '*.xml' | sort > "$tmp/list"
java -Xss8m -cp "$lab/tools/saxon/*" "$here/SaxonOracle.java" svrl "$2" "$tmp/list" "$tmp/out.jsonl" 2 2>/dev/null
run compare "$1" "$tmp/out.jsonl" "${6:-20}"
