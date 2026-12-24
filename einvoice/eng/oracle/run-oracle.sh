#!/usr/bin/env bash
# Runs the official checkers over a list of files. Needs the KoSIT validator jar and its
# XRechnung configuration, which are not part of this repository:
#   EVERYINVOICE_LAB=/path/to/lab ./run-oracle.sh kosit list.txt out.jsonl [threads]
#   EVERYINVOICE_LAB=/path/to/lab ./run-oracle.sh xslt a.xsl,b.xsl list.txt out.jsonl [threads]
#   EVERYINVOICE_LAB=/path/to/lab ./run-oracle.sh set <name in rule-sets.tsv> list.txt out.jsonl [threads]
#   ./run-oracle.sh values values.xsd in.tsv out.tsv
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
lab="${EVERYINVOICE_LAB:-/home/user/einvoice-lab}"
jar="$lab/tools/validator/validator-1.6.3-standalone.jar"
classes="${TMPDIR:-/tmp}/everyinvoice-oracle-classes"
if [ ! -f "$classes/Oracle.class" ] || [ "$here/Oracle.java" -nt "$classes/Oracle.class" ]; then
  mkdir -p "$classes"
  javac -d "$classes" -cp "$jar" "$here/Oracle.java"
fi
mode="$1"; shift
[ "$mode" = kosit ] && set -- "$lab/tools/validator-configuration-xrechnung" "$@"
if [ "$mode" = set ]; then name="$1"; shift; set -- "$lab/rules,$here/rule-sets.tsv,$name" "$@"; fi
exec java ${ORACLE_JAVA_OPTS:--Xmx3g -Xss16m} -cp "$classes:$jar" Oracle "$mode" "$@"
