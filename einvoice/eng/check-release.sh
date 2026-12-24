#!/usr/bin/env bash
# Called by .github/workflows/build.yml for a release: do its tag and its pre-release mark fit the version?
# TAG, PRERELEASE and SWITCH come from GitHub.
set -euo pipefail
cd "$(dirname "$0")/.."
version="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)"

fail() { echo "::error::$1"; exit 1; }
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || fail "Directory.Build.props has no proper version number."
[ "$TAG" = "v$version" ] || fail "The tag of this release must be v$version, the version in Directory.Build.props."
case "$version" in
  *-*) [ "$PRERELEASE" = true ] || fail "$version is a preview. Delete the release and the tag, and make it again with the pre-release mark." ;;
  *) [ "$PRERELEASE" = false ] || fail "$version is not a preview. Delete the release and the tag, and make it again without the pre-release mark." ;;
esac
if [ "${SWITCH:-}" != true ]; then
  echo "::warning::Nothing will be published: the repository variable PUBLISH_TO_NUGET is not true. See docs/en/releasing.md."
fi
echo "Release $TAG fits version $version"
