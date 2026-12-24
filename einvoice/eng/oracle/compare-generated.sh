#!/usr/bin/env bash
# Generates invoices in parts, runs the official KoSIT checker and everyinvoice on them and compares.
# Files with a difference are kept in WORK/different; the others are deleted after each part.
#   EVERYINVOICE_LAB=/path/to/lab ./compare-generated.sh WORK COUNT SEED [options of generate.py]
# EVERYINVOICE is the command to run everyinvoice, by default "everyinvoice". THREADS defaults to 2.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$1"; count="$2"; seed="$3"; shift 3
part=10000; threads="${THREADS:-2}"
mkdir -p "$work/different"; rm -f "$work/totals.json"
for ((first = 0; first < count; first += part)); do
  n=$((count - first < part ? count - first : part))
  rm -rf "$work/files"
  python3 "$here/generate.py" --out "$work/files" --count "$n" --first "$first" --seed "$seed" "$@"
  # Kept, so that a later version of everyinvoice can be compared again without the slow official run.
  # The hash is that of the generated files: results for other files must not be used.
  official="$work/official-$first-$n.jsonl"
  hash="$(find "$work/files" -name '*.xml' | LC_ALL=C sort | xargs -d '\n' cat | sha256sum | cut -d' ' -f1)"
  if [ -f "$official.sha256" ] && [ "$(cat "$official.sha256")" != "$hash" ]; then
    echo "The generated files are not those of $official: generate.py or its corpus changed. Use a new folder." >&2; exit 1
  fi
  if [ ! -f "$official" ]; then
    "$here/run-oracle.sh" kosit "$work/files/list.txt" "$official.part" "$threads" 2>/dev/null
    mv "$official.part" "$official"
  fi
  echo "$hash" > "$official.sha256"
  ${EVERYINVOICE:-everyinvoice} validate --batch "$work/files/list.txt" --out "$work/ours.jsonl" --threads "$threads" || true
  python3 "$here/compare.py" "$official" "$work/ours.jsonl" --keep "$work/different" --totals "$work/totals.json" --show 1 > "$work/part.txt" \
    || { echo "seed $seed, part from $first:"; cat "$work/part.txt"; }
done
rm -rf "$work/files"
python3 "$here/compare.py" --print-totals "$work/totals.json"
