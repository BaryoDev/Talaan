#!/usr/bin/env bash
# Gives the library another name: packages, projects, folders, namespaces EveryInvoice.*, the command, the
# guides, the page and the workflows. The namespaces s2industries.ZUGFeRD stay.
#
# Usage: eng/rename.sh <NewName>
#
# Works on the tree it lies in and changes files in place, so commit first. Afterwards:
#   dotnet test <NewName>.slnx     and     web/build.sh, which makes web/dist again
set -euo pipefail

old=EveryInvoice
new="${1:-}"
if ! [[ "$new" =~ ^[A-Z][A-Za-z0-9]{2,39}$ ]]; then
  echo "Usage: eng/rename.sh <NewName>. The name starts with a capital letter and has only letters and digits." >&2
  exit 2
fi
cd "$(dirname "$0")/.."
[ "$new" != "$old" ] || { echo "It already has this name." >&2; exit 2; }
# questions.json is where the page asks the owner to choose a name.
taken="$(grep -rIli --exclude=questions.json --exclude-dir={bin,obj,node_modules,artifacts,dist,TestResults} -- "$new" . || true)"
if [ -n "$taken" ]; then
  printf 'The word %s already occurs in these files, so the change could not be undone:\n%s\n' "$new" "$taken" >&2
  exit 2
fi

# Results of builds hold the old names. They are made again.
find . -name node_modules -prune -o -type d \( -name bin -o -name obj -o -name TestResults \) -prune -exec rm -rf {} +
rm -rf artifacts

targets=(.)
# Only while this is a folder of the Talaan repository: its two workflows for this folder.
if [ "$(git rev-parse --show-prefix 2>/dev/null)" = einvoice/ ]; then
  for workflow in ../.github/workflows/einvoice.yml ../.github/workflows/einvoice-rules.yml; do
    [ ! -f "$workflow" ] || targets+=("$workflow")
  done
fi

# Official rule files and web/dist are never touched. -I leaves out binary files such as the key.
export old new
grep -rIlZi --exclude-dir={node_modules,dist,rules,Schemas,.git} -- "$old" "${targets[@]}" | xargs -0r perl -pi -e '
  BEGIN { ($o, $n) = @ENV{qw(old new)}; }
  s/\Q$o\E/$n/g; s/\Q@{[lc $o]}\E/@{[lc $n]}/g; s/\Q@{[uc $o]}\E/@{[uc $n]}/g;'

# In reverse order, so that a folder is renamed after what is in it.
find . \( -name node_modules -o -name dist -o -name rules -o -name Schemas \) -prune -o -iname "*$old*" -print0 | sort -rz |
  while IFS= read -r -d '' path; do
    name="$(basename "$path")"
    changed="${name//$old/$new}"; changed="${changed//${old,,}/${new,,}}"
    mv "$path" "$(dirname "$path")/$changed"
  done

left="$(grep -rIli --exclude-dir={node_modules,dist,rules,Schemas,.git} -- "$old" "${targets[@]}" || true)"
left+="$(find . \( -name node_modules -o -name dist \) -prune -o -iname "*$old*" -print)"
[ -z "$left" ] || { echo "The old name is still in: $left" >&2; exit 1; }
echo "Renamed to $new. Now run: dotnet test $new.slnx, then web/build.sh"
