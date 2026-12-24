#!/bin/bash
# Checks PDF files with veraPDF. Usage: check.sh [--flavour 3b] file.pdf ...
# Needs Java 11 and Maven. The libraries come from Maven Central and are kept in VERAPDF_CACHE.
# Without --flavour each file is checked against the PDF/A level it claims, and that level must be PDF/A-3.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
cache="${VERAPDF_CACHE:-$HOME/.cache/everyinvoice-verapdf}"
mkdir -p "$cache/lib" "$cache/classes"
if [ ! -f "$cache/ready" ] || [ "$here/pom.xml" -nt "$cache/ready" ]; then
  cp "$here/pom.xml" "$cache/pom.xml"
  mvn -q -B -f "$cache/pom.xml" org.apache.maven.plugins:maven-dependency-plugin:3.8.1:copy-dependencies -DoutputDirectory="$cache/lib" >&2
  touch "$cache/ready"
fi
if [ "$here/VeraPdfCheck.java" -nt "$cache/classes/VeraPdfCheck.class" ]; then
  javac -d "$cache/classes" -cp "$cache/lib/*" "$here/VeraPdfCheck.java" 2> >(grep -v "^Picked up" >&2)
fi
java -cp "$cache/classes:$cache/lib/*" VeraPdfCheck "$@" 2> >(grep -v "^Picked up\|^WARNING\|^INFO" >&2)
