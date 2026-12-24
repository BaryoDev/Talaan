#!/usr/bin/env python3
"""Opens or updates the pull requests with new rules, and one issue for what a person has to do.

Called by .github/workflows/rules.yml with the results of rules-update.py: rules-propose.py FOLDER
Needs a complete clone with the default branch checked out, git with push rights, and gh. Never merges.
"""
import json
import pathlib
import re
import subprocess
import sys

BOT = "41898282+github-actions[bot]@users.noreply.github.com"
SETS = {"en16931": "EN 16931 rules", "xrechnung": "XRechnung rules", "peppol": "Peppol BIS Billing 3",
        "france": "French rules of FNFE-MPE", "poland": "Polish FA(3) schema"}
REPOSITORY = "repos/{owner}/{repo}"    # gh fills this in
ISSUE = "Rules: something to do by hand"
# A patch may only touch these. It comes from a job that worked with files from outside.
ALLOWED = re.compile(r"(README(\.de)?\.md|eng/rules-watch\.json|(docs|samples|src|tests)/[^\x00-\x1f]+\.(cs|md|txt|sha256|sch|xsd|xml))")


def git(*arguments):
    return subprocess.run(["git", *arguments], check=True, stdout=subprocess.PIPE, text=True).stdout.strip()


def gh(*arguments):
    return subprocess.run(["gh", *arguments], check=True, stdout=subprocess.PIPE, text=True).stdout


def propose(folder, result, base):
    identity, version, passed = result["id"], result["version"], result["state"] == "passed"
    branch, title = f"rules/{identity}", f"{SETS[identity]} {version}" + ("" if passed else " (tests failed)")
    marker = f"<!-- rules-update: {identity} {version} -->"
    body = folder / "body-with-marker.md"
    body.write_text(marker + "\n" + (folder / "body.md").read_text(encoding="utf-8"), encoding="utf-8")

    # The owner before the colon leaves out forks that have a branch with the same name.
    requests = json.loads(gh("api", f"{REPOSITORY}/pulls?state=all&per_page=100&head={{owner}}:{branch}"))
    number = next((r["number"] for r in requests if r["state"] == "open"), None)
    if number is None and any(not r["merged_at"] and marker in (r["body"] or "") for r in requests):
        return f"{title}: a pull request for this version was closed without merging, so it is not opened again."

    tip = git("ls-remote", "origin", f"refs/heads/{branch}").split("\t")[0]
    if tip:
        git("fetch", "--quiet", "origin", f"refs/heads/{branch}")
        authors = set(git("log", "--format=%ae", f"{base}..{tip}").split())
        if number and authors - {BOT}:
            return f"{title}: somebody added commits to {branch}, so the branch and pull request #{number} are left alone."

    git("switch", "--quiet", "--force-create", branch, base)
    git("apply", "--index", "--whitespace=nowarn", str(folder / "change.patch"))
    # Names and kinds of files: only ordinary files, no links or programs.
    for line in git("diff", "--cached", "--raw", "--no-renames", "-z", "HEAD").split("\0:"):
        about, _, path = line.lstrip(":").partition("\0")
        if not ALLOWED.fullmatch(path.rstrip("\0")) or about.split(" ")[1] not in ("100644", "000000"):
            raise ValueError(f"The patch changes {path!r}, which an update of rules must not do.")
    git("-c", "user.name=github-actions[bot]", "-c", f"user.email={BOT}", "commit", "--quiet", "--message", f"{SETS[identity]} {version}")
    if not tip or git("diff", "--name-only", tip, "HEAD") or git("merge-base", base, tip) != git("rev-parse", base):
        git("push", "--quiet", f"--force-with-lease=refs/heads/{branch}:{tip}", "origin", f"HEAD:refs/heads/{branch}")
    texts = ["--raw-field", f"title={title}", "--field", f"body=@{body}", "--jq", ".html_url"]
    if number:
        return f"{title}: updated " + gh("api", "--method", "PATCH", f"{REPOSITORY}/pulls/{number}", *texts).strip()
    return f"{title}: opened " + gh("api", "--method", "POST", f"{REPOSITORY}/pulls", "--raw-field", f"head={branch}", "--raw-field", f"base={base}", *texts).strip()


def update_issue(folder, text):
    issue = next((i["number"] for i in json.loads(gh("api", f"{REPOSITORY}/issues?state=open&per_page=100&creator=github-actions%5Bbot%5D"))
                  if i["title"] == ISSUE and "pull_request" not in i), None)
    if not text:
        if issue:
            gh("api", "--method", "PATCH", f"{REPOSITORY}/issues/{issue}", "--raw-field", "state=closed")
            return f"Closed issue #{issue}: nothing to do by hand any more"
        return "Nothing to do by hand"
    file = folder / "issue.md"
    file.write_text(text, encoding="utf-8")
    texts = ["--field", f"body=@{file}", "--jq", ".html_url"]
    if issue:
        return "Updated " + gh("api", "--method", "PATCH", f"{REPOSITORY}/issues/{issue}", *texts).strip()
    return "Opened " + gh("api", "--method", "POST", f"{REPOSITORY}/issues", "--raw-field", f"title={ISSUE}", *texts).strip()


def main():
    results = pathlib.Path(sys.argv[1]).resolve()
    base = gh("api", REPOSITORY, "--jq", ".default_branch").strip()
    if git("branch", "--show-current") != base:
        sys.exit(f"::error::Start this workflow from the branch {base}.")
    issue = (results / "rules-by-hand/by-hand.md").read_text(encoding="utf-8")
    broken = False
    for file in sorted(results.glob("*/result.json")):
        result = json.loads(file.read_text(encoding="utf-8"))
        if result["id"] not in SETS or not re.fullmatch(r"[0-9a-f.-]{0,40}", result["version"]) or result["state"] not in ("passed", "failed", "by-hand"):
            sys.exit(f"{file}: not a result of rules-update.py")
        if result["state"] == "by-hand":
            issue += ("\n" if issue else "") + (file.parent / "body.md").read_text(encoding="utf-8")
            continue
        try:
            print(propose(file.parent, result, base))
        except (subprocess.CalledProcessError, ValueError) as error:
            broken = True
            print(f"::error::{SETS[result['id']]}: no pull request. {error}".replace("\n", " "))
            print("If gh says that Actions may not create pull requests: Settings, Actions, General, Workflow permissions.")
        git("switch", "--quiet", "--force", base)
        git("clean", "--quiet", "--force", "-d")
    print(update_issue(results, issue))
    sys.exit(1 if broken else 0)


if __name__ == "__main__":
    main()
