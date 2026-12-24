#!/usr/bin/env bash
# Generates invoices in parts, runs the official KoSIT checker and resibo on them and compares.
# Files with a difference are kept in WORK/different; the others are deleted after each part.
#   RESIBO_LAB=/path/to/lab ./compare-generated.sh WORK COUNT SEED [options of generate.py]
# RESIBO is the command to run resibo, by default "resibo". THREADS defaults to 2.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$1"; count="$2"; seed="$3"; shift 3
part=10000; threads="${THREADS:-2}"
mkdir -p "$work/different"
for ((first = 0; first < count; first += part)); do
  n=$((count - first < part ? count - first : part))
  rm -rf "$work/files"
  python3 "$here/generate.py" --out "$work/files" --count "$n" --first "$first" --seed "$seed" "$@"
  "$here/run-oracle.sh" kosit "$work/files/list.txt" "$work/official.jsonl" "$threads" 2>/dev/null
  ${RESIBO:-resibo} validate --batch "$work/files/list.txt" --out "$work/ours.jsonl" --threads "$threads" || true
  python3 "$here/compare.py" "$work/official.jsonl" "$work/ours.jsonl" --keep "$work/different" --totals "$work/totals.json" --show 1 > "$work/part.txt" \
    || { echo "seed $seed, part from $first:"; cat "$work/part.txt"; }
done
rm -rf "$work/files"
python3 "$here/compare.py" --print-totals "$work/totals.json"
