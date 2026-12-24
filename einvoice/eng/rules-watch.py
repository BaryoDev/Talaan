#!/usr/bin/env python3
"""Looks for new versions of the official rules and prints a report in Markdown.

Reads only the names of git tags and the hashes of two paths. It downloads no rule files and no
test files. Prints nothing when everything is up to date. Fails when a publisher cannot be reached.

Usage: eng/rules-watch.py [rules-watch.json]
"""
import json
import pathlib
import re
import subprocess
import sys
import tempfile


def git(*arguments):
    return subprocess.run(["git", *arguments], check=True, stdout=subprocess.PIPE, text=True, timeout=300).stdout


def order(version):
    return [int(part) for part in re.findall(r"\d+", version)]


def newer_tags(entry):
    found = {}
    for line in git("ls-remote", "--tags", "--refs", f"https://github.com/{entry['repository']}").splitlines():
        tag = line.split("refs/tags/", 1)[1]
        match = re.fullmatch(entry["pattern"], tag)
        if match:
            found[match[1]] = tag
    if entry["supported"] not in found:
        sys.exit(f"{entry['name']}: the supported version {entry['supported']} is not among the tags. Check the pattern.")
    return [found[v] for v in sorted(found, key=order) if order(v) > order(entry["supported"])]


def current_hashes(repository, paths):
    with tempfile.TemporaryDirectory() as folder:
        # Only the list of files, not their contents.
        git("clone", "--quiet", "--depth", "1", "--filter=blob:none", "--no-checkout", f"https://github.com/{repository}", folder)
        return {path: git("-C", folder, "rev-parse", f"HEAD:{path}").strip() for path in paths}


def main():
    source = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else pathlib.Path(__file__).with_name("rules-watch.json")
    config = json.loads(source.read_text(encoding="utf-8"))
    report = []
    for entry in config["tags"]:
        for tag in newer_tags(entry):
            report.append(f"- **{entry['name']}**: [{tag}](https://github.com/{entry['repository']}/tree/{tag}) is out, "
                          f"supported is {entry['supported']}. Where: `{entry['where']}`")
    for repository in dict.fromkeys(entry["repository"] for entry in config["files"]):
        entries = [entry for entry in config["files"] if entry["repository"] == repository]
        now = current_hashes(repository, [entry["path"] for entry in entries])
        for entry in entries:
            if now[entry["path"]] != entry["supported"]:
                report.append(f"- **{entry['name']}**: [{entry['path']}](https://github.com/{repository}/tree/HEAD/{entry['path']}) "
                              f"has changed, it is now `{now[entry['path']]}`. Where: `{entry['where']}`")
    if report:
        print("The publishers have newer rules than this repository supports.\n")
        print("\n".join(report))
        print("\nThe steps are in `docs/en/updating-rules.md`, section \"For maintainers\". Do not add the "
              "publishers' test suites to this repository: they are kept apart for the final check.")


if __name__ == "__main__":
    main()
