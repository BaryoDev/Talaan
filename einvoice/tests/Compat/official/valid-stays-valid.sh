#!/usr/bin/env bash
# Does the replacement change files that were already valid?
# Writes the comparison invoices with both packages, checks every pair that differs with the official
# rules, and prints a table. A pair that was valid before must stay valid.
#   ZUGFERD_DOCS=<documentation folder of ZUGFeRD-csharp> EVERYINVOICE_LAB=<lab, see eng/oracle> valid-stays-valid.sh [work folder] [threads]
# A work folder with pairs/ in it is not exported again, and files that are already checked are skipped.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
docs="${ZUGFERD_DOCS:?folder with zugferd10, zugferdi201 and zugferd240en}"
export EVERYINVOICE_LAB="${EVERYINVOICE_LAB:-/home/user/einvoice-lab}"
work="${1:-$(mktemp -d)}"; threads="${2:-2}"
tools="$EVERYINVOICE_LAB/tools"
mkdir -p "$work/classes" "$work/rules20"

if [ ! -f "$work/pairs/index.txt" ]; then
  COMPAT_EXPORT="$work/pairs" dotnet test "$here/../Compat.Tests" -c Release --filter "ClassName~EquivalenceTests"
fi

if [ ! -f "$work/rules20/extended.xslt" ]; then
  for profile in "BASICWL und MINIMUM/zugferd2p0_basicwl_minimum" EN16931/zugferd2p0_en16931 EXTENDED/zugferd2p0_extended; do
    schematron="$docs/zugferdi201/Schema/$profile"
    sed 's/<schema xmlns="http:\/\/purl.oclc.org\/dsdl\/schematron"/& queryBinding="xslt2"/' "$schematron.sch" > "$work/rules20/source.sch"
    java -cp "$tools/saxon/*" net.sf.saxon.Transform -s:"$work/rules20/source.sch" -xsl:"$tools/schxslt/2.0/pipeline-for-svrl.xsl" -o:"$work/rules20/${profile#*2p0_}.xslt"
    cp "${schematron}_codedb.xml" "$work/rules20/"
  done
fi

[ "$here/SchemaCheck.java" -nt "$work/classes/SchemaCheck.class" ] && javac -d "$work/classes" -cp "$tools/saxon/*" "$here/SchemaCheck.java"
for side in old new; do
  python3 "$here/pairs.py" lists "$work" "$side"
  java -Xmx1200m -cp "$work/classes:$tools/saxon/*" SchemaCheck "$docs" "$work/rules20" "$work/$side.schema.txt" "$work/$side.schema.tsv" "$threads"
  [ -f "$work/$side.kosit.jsonl" ] && [ "$(wc -l < "$work/$side.kosit.jsonl")" = "$(wc -l < "$work/$side.kosit.txt")" ] && continue
  ORACLE_JAVA_OPTS="-Xmx1200m -Xss16m" "$here/../../../eng/oracle/run-oracle.sh" kosit "$work/$side.kosit.txt" "$work/$side.kosit.jsonl" "$threads"
done
python3 "$here/pairs.py" table "$work"
