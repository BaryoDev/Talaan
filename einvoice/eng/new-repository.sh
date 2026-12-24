#!/usr/bin/env bash
# Makes a repository of its own from this folder, with the history of this folder.
#
# Usage: eng/new-repository.sh <target folder> <owner/name on GitHub> [default branch, normally main]
#
# Run it in a complete clone of the Talaan repository. It takes what is committed there and changes
# nothing in it. The result is a new local repository with one more commit, for the addresses and
# paths. It does not push: the commands for that are printed at the end.
#
# If the library gets another name, run eng/rename.sh first and commit. Afterwards the address may
# hold the new name already, and rename.sh would refuse.
set -euo pipefail

usage() { sed -n '4p' "$0" | cut -c3- >&2; exit 2; }
fail() { echo "$1" >&2; exit 1; }
[ $# -ge 2 ] && [ $# -le 3 ] || usage
target="$1" address="$2" branch="${3:-main}"
[[ "$address" =~ ^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9._-]+$ ]] || usage
git check-ref-format --branch "$branch" > /dev/null || usage
[ ! -e "$target" ] || [ -z "$(ls -A "$target")" ] || fail "$target exists and is not empty."
[[ "$target" = /* ]] || target="$PWD/$target"

cd "$(dirname "$0")/.."
source="$(git rev-parse --show-toplevel)"
folder="$(git rev-parse --show-prefix)"; folder="${folder%/}"
[ -n "$folder" ] || fail "This is a repository of its own already."
[ "$(git rev-parse --is-shallow-repository)" = false ] || fail "This clone has only part of the history. Run: git fetch --unshallow"
[[ "$target/" != "$source/"* ]] || fail "The target must be outside of $source."
[ -z "$(git status --porcelain -- .)" ] || echo "Note: changes that are not committed are left out." >&2
old="$(git show "HEAD:$folder/Directory.Build.props" | sed -n 's:.*<RepositoryUrl>https\://github.com/\(.*\)</RepositoryUrl>.*:\1:p')"
[ -n "$old" ] || fail "Directory.Build.props names no repository address."

mkdir -p "$target"
target="$(cd "$target" && pwd)"

echo "Taking the history of $folder ..."
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
git clone --quiet --no-local --no-tags "$source" "$work/clone"
git -C "$work/clone" checkout --quiet --detach "$(git rev-parse HEAD)"
split="$(git -C "$work/clone" subtree split --quiet --prefix="$folder")"
git init --quiet --initial-branch="$branch" "$target"
cd "$target"
git fetch --quiet "$work/clone" "$split"
git reset --quiet --hard "$split"
# The person who runs this makes the last commit, with the name that is set up in the source.
for key in user.name user.email; do
  value="$(git -C "$source" config "$key" || true)"
  [ -z "$value" ] || git config "$key" "$value"
done

export folder old address branch
# Text files that are ours. Official rule files are never touched, and web/dist is made by web/build.sh.
ours() { git grep -IlzE "$1" -- . ':!*/rules/*' ':!*/Schemas/*' ':!web/dist' ':!eng/new-repository.sh' ':!eng/rename.sh' || true; }
ours "$old|$folder/" | xargs -0r perl -pi -e '
  s{\Qhttps://github.com/$ENV{old}\E/tree/[\w.-]+/\Q$ENV{folder}\E(?![\w/-])}{https://github.com/$ENV{address}}g;
  s{\Q$ENV{old}\E(?![\w-])}{$ENV{address}}g;
  s{(?<![\w./-])\Q$ENV{folder}\E/(?=src|tests|samples|docs|eng|web|artifacts|\.github)}{}g;'
perl -pi -e 's{^(    branches: \[)main(\])}{$1$ENV{branch}$2}' .github/workflows/build.yml

# Sentences that are only true inside the old repository.
perl -0pi -e 's{^#\n# This file does nothing while.*?\n(?=\n)}{}ms' .github/workflows/build.yml
perl -0pi -e 's{ Everything lives under\n`\Q$ENV{folder}\E/`.*? is changed\.\n}{\n}s; s{ `tests/Talaan\.Tests/\nXlsxSecurityTests\.cs`[^\n]*\n}{\n}s' ARCHITECTURE.md

[ -f NOTICE ] || fail "NOTICE is missing."
if [ ! -f LICENSE ]; then
  # The shortest one is the plain text. The one of KoSIT has a remark about XRechnung at the end.
  licence="$(grep -l "Apache License" src/*/LICENSE.txt | xargs -r ls -Sr | head -1)"
  [ -n "$licence" ] || fail "No Apache licence text found."
  cp "$licence" LICENSE
fi
if [ -f "$source/.gitignore" ]; then
  { cat .gitignore; grep -vxFf .gitignore "$source/.gitignore" || true; } > "$work/ignore"
  cp "$work/ignore" .gitignore
fi
# The script has done its work.
git rm --quiet eng/new-repository.sh

git add --all
git commit --quiet --message "Move to a repository of its own

Addresses, workflows and paths now belong to $address."

echo
echo "Done: $target, branch $branch, $(git rev-list --count HEAD) commits."
left="$(ours "$old|$folder/")"
[ -z "$left" ] || { echo "Look at these files, they may still speak of the old place:"; tr '\0' '\n' <<< "$left"; }
cat <<TEXT

Next:
  1. Create the repository $address on GitHub, empty: no readme, no licence, no .gitignore.
  2. git -C "$target" remote add origin https://github.com/$address.git
  3. git -C "$target" push -u origin $branch
  4. Follow docs/en/releasing.md, section "Set up once".
TEXT
