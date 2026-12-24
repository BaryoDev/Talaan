#!/usr/bin/env bash
# Compares random XPath expressions with Saxon. Usage: xpath.sh [count=20000] [seed=1] [max shown=40]
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
lab=${EVERYINVOICE_LAB:-/home/user/einvoice-lab}
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
run() { dotnet "$here/bin/Release/net8.0/EveryInvoice.Differential.dll" "$@"; }
[ -n "${NO_BUILD:-}" ] || dotnet build "$here" -c Release -v q -nologo >&2
run xpath-generate "$tmp/in.jsonl" "${1:-20000}" "${2:-1}"
java -cp "$lab/tools/saxon/*" "$here/SaxonOracle.java" xpath "$tmp/in.jsonl" "$tmp/out.jsonl" 2>/dev/null
run xpath-compare "$tmp/in.jsonl" "$tmp/out.jsonl" "${3:-40}"
