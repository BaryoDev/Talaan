#!/usr/bin/env bash
# Changes the version of all packages: Directory.Build.props and every place in the guides that names it.
# Usage: eng/set-version.sh <version>, for example 0.2.0 or 0.2.0-preview.1
set -euo pipefail
export new="${1:-}"
if ! [[ "$new" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z]+(\.[0-9A-Za-z]+)*)?$ ]]; then
  echo "Usage: eng/set-version.sh <version>, for example 0.2.0 or 0.2.0-preview.1" >&2
  exit 2
fi
cd "$(dirname "$0")/.."
old="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)"
[ -n "$old" ] || { echo "No version in Directory.Build.props" >&2; exit 1; }
[ "$old" != "$new" ] || { echo "The version is $new already."; exit 0; }
export old

perl -pi -e 's{<Version>\Q$ENV{old}\E</Version>}{<Version>$ENV{new}</Version>}' Directory.Build.props
# In the guides only as the version of a package.
grep -rlZF --include='*.md' -- "$old" README.md README.de.md docs src/*/README.md | xargs -0r perl -pi -e '
  s{((?:PackageReference|PackageVersion) Include="[^"]+" Version=")\Q$ENV{old}\E(?=")}{$1$ENV{new}}g;
  s{(--version )\Q$ENV{old}\E(?=\s|$)}{$1$ENV{new}}g;'
echo "$old -> $new"
git diff --stat 2>/dev/null || true
