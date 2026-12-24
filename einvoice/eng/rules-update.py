#!/usr/bin/env python3
"""Looks for newer official rules and puts them into this repository.

  rules-update.py list             the sets with a newer version, as JSON on one line
  rules-update.py by-hand          Markdown: what is new but cannot be changed by this script; else nothing
  rules-update.py apply ID         change the files of one set to its newest version, or change nothing
  rules-update.py check            no network: could the files still be changed? (they are found by patterns)
  rules-update.py result ID DIR    apply, run the tests, and write DIR/result.json, body.md and change.patch

.github/workflows/rules.yml runs this every week and opens the pull requests with rules-propose.py.

From the publishers it reads tag names, folder listings, licence files and the named rule files. It never
downloads their test files: those are kept apart for the final check. Whatever comes from a publisher is
untrusted: versions must be numbers, files must be XML of the expected kind, and nothing goes through a shell.
"""
import argparse
import datetime
import hashlib
import io
import json
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.parsers.expat
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
STATE = "eng/rules-watch.json"
MAX_BYTES = 20_000_000
SCHEMATRON, SCHEMA = "http://purl.oclc.org/dsdl/schematron schema", "http://www.w3.org/2001/XMLSchema schema"
SCENARIOS = "http://www.xoev.de/de/validator/framework/1/scenarios scenarios"
MONTHS = {"en": "January February March April May June July August September October November December".split(),
          "de": "Januar Februar März April Mai Juni Juli August September Oktober November Dezember".split()}


class ByHand(Exception):
    """The change cannot be made by this script. The text says why, for the issue."""


# ---- the publishers ----

def git(*arguments):
    environment = {**os.environ, "GIT_TERMINAL_PROMPT": "0"}
    return subprocess.run(["git", *arguments], check=True, stdout=subprocess.PIPE, text=True, timeout=300, env=environment).stdout


def order(version):
    return [int(part) for part in re.findall(r"\d+", version)]


def tags(repository, pattern):
    """Version -> (tag, commit), for the tags that match the pattern completely."""
    found = {}
    for line in git("ls-remote", "--tags", f"https://github.com/{repository}").splitlines():
        commit, name = line.split("\trefs/tags/", 1)
        # An annotated tag has a second line, name^{}, with the commit. It comes after the first.
        match = re.fullmatch(pattern, name.removesuffix("^{}"), re.ASCII)
        if match and re.fullmatch("[0-9a-f]{40}", commit):
            found[match[1]] = (name.removesuffix("^{}"), commit)
    return found


def listing(repository, path):
    """(commit, hash of the path, names of the files or folders in it). Fetches no file contents."""
    with tempfile.TemporaryDirectory() as folder:
        git("clone", "--quiet", "--depth", "1", "--filter=tree:0", "--no-checkout", f"https://github.com/{repository}", folder)
        commit, identity = git("-C", folder, "rev-parse", "HEAD", f"HEAD:{path}").split()
        names = []
        if git("-C", folder, "cat-file", "-t", identity).strip() == "tree":
            recursive = [] if repository == "phax/phive-rules" else ["-r"]
            names = git("-C", folder, "ls-tree", "-z", "--name-only", *recursive, identity).rstrip("\0").split("\0")
        return commit, identity[:12], names


def download(repository, commit, path):
    return fetch(f"https://raw.githubusercontent.com/{repository}/{commit}/{urllib.parse.quote(path)}", path, repository)


def released(repository, tag, archive, paths, root):
    """Reads the named files from a zip file of a release. Everything else in it stays closed."""
    data = fetch(f"https://github.com/{repository}/releases/download/{tag}/{archive}", archive, repository)
    files = {}
    try:
        with zipfile.ZipFile(io.BytesIO(data)) as content:
            for name in paths:
                if content.getinfo(name).file_size > MAX_BYTES:
                    raise ByHand(f"`{name}` in `{archive}` is larger than {MAX_BYTES} bytes.")
                files[name] = expect_xml(name, content.read(name), root)
    except (KeyError, zipfile.BadZipFile) as error:
        raise ByHand(f"`{archive}` does not have the contents it had so far.") from error
    return files


def fetch(url, path, repository):
    for attempt in range(3):
        try:
            with urllib.request.urlopen(url, timeout=60) as answer:
                data = answer.read(MAX_BYTES + 1)
            break
        except urllib.error.HTTPError as error:
            if error.code == 404:
                raise ByHand(f"`{path}` is not in https://github.com/{repository} for that version. The publisher may not have finished the release, or may have moved it.") from error
            if attempt == 2:
                raise
        except (urllib.error.URLError, TimeoutError):
            if attempt == 2:
                raise
        time.sleep(5)
    if len(data) > MAX_BYTES:
        raise ByHand(f"`{path}` is larger than {MAX_BYTES} bytes.")
    return data


def expect_xml(path, data, root):
    seen = []
    parser = xml.parsers.expat.ParserCreate(namespace_separator=" ")
    parser.StartElementHandler = lambda name, _: seen or seen.append(name)

    def refuse(*_):
        raise ByHand(f"`{path}` declares XML entities, which no rule file did so far.")
    parser.EntityDeclHandler = refuse
    try:
        parser.Parse(data, True)
    except xml.parsers.expat.ExpatError as error:
        raise ByHand(f"`{path}` is not well-formed XML.") from error
    # root may be only a namespace: a file that others include has another root element.
    if seen[0] != root and seen[0].split(" ")[0] != root:
        raise ByHand(f"`{path}` is not the kind of file it should be.")
    return data


# ---- this repository ----

class Tree:
    """The files of this repository. Changes are kept in memory, so a failed update changes nothing."""

    def __init__(self):
        self.changed = {}

    def read(self, path):
        return (self.changed[path] if path in self.changed else (ROOT / path).read_bytes()).decode("utf-8")

    def write(self, path, data):
        self.changed[path] = data if isinstance(data, bytes) else data.encode("utf-8")

    def add(self, path, data):
        """For rule files: a version that is already here is never overwritten with something else."""
        if (ROOT / path).exists() and (ROOT / path).read_bytes() != data:
            raise ByHand(f"`{path}` exists already with other contents.")
        self.write(path, data)

    def edit(self, path, pattern, replacement):
        """Replaces the only match of a pattern. replacement is text (used as it is) or a function."""
        text = self.read(path)
        matches = list(re.finditer(pattern, text, re.MULTILINE))
        if len(matches) != 1:
            raise ByHand(f"`{path}`: expected one match for `{pattern}`, found {len(matches)}. The file was rewritten; "
                         "eng/rules-update.py has to follow.")
        new = replacement(matches[0]) if callable(replacement) else replacement
        self.write(path, text[:matches[0].start()] + new + text[matches[0].end():])

    def save(self):
        for path, data in self.changed.items():
            (ROOT / path).parent.mkdir(parents=True, exist_ok=True)
            (ROOT / path).write_bytes(data)
        return sorted(self.changed)


def state():
    return json.loads((ROOT / STATE).read_text(encoding="utf-8"))


def entry_of(identity):
    return next((entry for entry in state()["sets"] if entry["id"] == identity), None) or sys.exit(f"There is no set {identity} in {STATE}.")


def set_supported(tree, identity, version):
    tree.edit(STATE, rf'("id": "{identity}", "supported": ")[^"]+', lambda m: m[1] + version)


def names(version):
    return version.replace(".", "_").replace("-", "_")


def joined(versions, word):
    versions = sorted(versions, key=order)
    return versions[0] if len(versions) == 1 else ", ".join(versions[:-1]) + f" {word} " + versions[-1]


def add_checksums(tree, folder, files):
    path = "tests/EveryInvoice.Validation.Tests/data/rule-files.sha256"
    lines = tree.read(path).splitlines()
    package = folder.split("/")[0]
    last = max((number for number, line in enumerate(lines) if line[66:].startswith(package + "/")), default=len(lines) - 1)
    lines[last + 1:last + 1] = [f"{hashlib.sha256(data).hexdigest()}  {folder}/{name}" for name, data in sorted(files.items())]
    tree.write(path, "\n".join(lines) + "\n")


def table_row(tree, start, version, code):
    """Changes the version and the last column of one row of the rules table, in both languages."""
    for language in "en", "de":
        tree.edit(f"docs/{language}/countries-and-rules.md", rf"^(\| {start}[^|\n]*\| )([^|\n]*)( \|[^|\n]*\| )([^|\n]*)( \|)$",
                  lambda m: m[1] + version(m[2]) + m[3] + code(m[4]) + m[5])


# ---- the changes for each set: these use no network, so "check" can try them ----

EN_FILES = {f"EN16931-{s}-validation-preprocessed.sch": f"{s.lower()}/schematron/preprocessed/EN16931-{s}-validation-preprocessed.sch" for s in ("CII", "UBL")}
DE_FILES = ["schematron/common.sch", "schematron/cii/XRechnung-CII-validation.sch", "schematron/ubl/XRechnung-UBL-validation.sch"]


def en_versions(tree):
    return re.findall(r'public static RuleSet Version[\d_]+ \{ get; \} = Create\("([\d.]+)"\)', tree.read("src/EveryInvoice.Rules.EN16931/En16931Rules.cs"))


def change_en16931(tree, version, files):
    code = "src/EveryInvoice.Rules.EN16931/En16931Rules.cs"
    before = en_versions(tree)
    lower = [v for v in before if order(v) < order(version)]
    if version in before:
        return
    if not lower:
        raise ByHand(f"EN 16931 rules {version} are older than every version here.")
    below = re.escape(max(lower, key=order))
    versions = before + [version]
    for name, data in files.items():
        tree.add(f"src/EveryInvoice.Rules.EN16931/rules/{version}/{name}", data)
    add_checksums(tree, f"EN16931/{version}", files)
    tree.edit(code, rf"^ *///[^\n]*\n(?= *public static RuleSet Version[\d_]+ \{{ get; \}} = Create\(\"{below}\"\))",
              lambda m: f'    /// <summary>Version {version}.</summary>\n    public static RuleSet Version{names(version)} {{ get; }} = Create("{version}");\n\n' + m[0])
    newest = sorted(versions, key=order, reverse=True)
    tree.edit(code, r"(public static RuleSet Current => )Version[\d_]+;", lambda m: f"{m[1]}Version{names(newest[0])};")
    tree.edit(code, r"new\[\] \{ Version[\d_]+(, Version[\d_]+)* \}", "new[] { " + ", ".join("Version" + names(v) for v in newest) + " }")
    notice = "src/EveryInvoice.Rules.EN16931/NOTICE.txt"
    tree.edit(notice, r"^rules/\d[\d.]*(, rules/\d[\d.]*)*$", ", ".join("rules/" + v for v in sorted(versions, key=order)))
    tree.edit(notice, r"Schematron, versions? [\d.]+\d((, | and )[\d.]+\d)*\.$", f"Schematron, versions {joined(versions, 'and')}.")
    tree.edit("src/EveryInvoice.Cli/RuleSets.cs", rf'^ *new\("cen-{below}"',
              lambda m: f'        new("cen-{version}", "EN 16931 rules {version} alone, whatever profile the invoice declares", true, _ => Cen("{version}")),\n' + m[0])
    tree.edit("README.md", r"(Official European rules, versions? )[^|]*(?= \|)", lambda m: m[1] + joined(versions, "and"))
    tree.edit("README.de.md", r"(Amtliche europäische Regeln, Version(?:en)? )[^|]*(?= \|)", lambda m: m[1] + joined(versions, "und"))
    table_row(tree, r"EN 16931 \(", lambda _: ", ".join(sorted(versions, key=order)), lambda _: ", ".join(f"`cen-{v}`" for v in sorted(versions, key=order)))


def change_xrechnung(tree, version, files, specification, schematron, en16931):
    code = "src/EveryInvoice.Rules.Germany/GermanRules.cs"
    day = datetime.date.fromisoformat(version)
    text = {language: f"{day.day}{'.' if language == 'de' else ''} {MONTHS[language][day.month - 1]} {day.year}" for language in MONTHS}
    if f"XRechnung_{names(version)}" in tree.read(code):
        return
    for name, data in files.items():
        tree.add(f"src/EveryInvoice.Rules.Germany/rules/{version}/{name}", data)
    add_checksums(tree, f"Germany/{version}", files)
    newest = re.search(r"public static RuleSet Current => (XRechnung_[\d_]+);", tree.read(code))[1]
    released = newest.replace("XRechnung_", "").replace("_", "")
    tree.edit(code, rf"^ *private static readonly Lazy<RuleSet> Release{released} = ",
              lambda m: f'''    private static readonly Lazy<RuleSet> Release{day:%Y%m%d} = new(() => Create(
        folder: "{version}", xrechnung: "{specification}", schematron: "{schematron}", en16931: "{en16931}", validFrom: new DateTime({day.year}, {day.month}, {day.day})));

''' + m[0])
    tree.edit(code, rf"^ *///[^\n]*\n(?= *public static RuleSet {newest} => )",
              lambda m: f'''    /// <summary>XRechnung {specification}, configuration of {text["en"]}, with EN 16931 rules {en16931}.</summary>
    public static RuleSet XRechnung_{names(version)} => Release{day:%Y%m%d}.Value;

''' + m[0])
    tree.edit(code, r"(public static RuleSet Current => )XRechnung_[\d_]+;", lambda m: f"{m[1]}XRechnung_{names(version)};")
    tree.edit(code, r"(All => new\[\] \{ )(?=XRechnung_)", lambda m: f"{m[1]}XRechnung_{names(version)}, ")
    notice = "src/EveryInvoice.Rules.Germany/NOTICE.txt"
    tree.write(notice, tree.read(notice).rstrip("\n") + f'''
rules/{version}/scenarios.xml
  Validator Configuration XRechnung {specification}, release {version}
  https://github.com/itplr-kosit/validator-configuration-xrechnung
rules/{version}/schematron
  XRechnung Schematron {schematron}
  https://github.com/itplr-kosit/xrechnung-schematron
''')
    tree.edit("src/EveryInvoice.Cli/RuleSets.cs", r'"EN 16931 rules [\d.]+ and XRechnung rules [\d.]+,', f'"EN 16931 rules {en16931} and XRechnung rules {schematron},')
    tree.edit("src/EveryInvoice.Cli/RuleSets.cs", r"(var german = GermanRules\.)XRechnung_[\d_]+;", lambda m: f"{m[1]}XRechnung_{names(version)};")
    tree.edit("README.md", r"(Official XRechnung rules, release of )[^|]*(?= \|)", lambda m: m[1] + text["en"])
    tree.edit("README.de.md", r"(Amtliche Regeln der XRechnung, Ausgabe vom )[^|]*(?= \|)", lambda m: m[1] + text["de"])
    table_row(tree, r"XRechnung \(", lambda old: re.sub(r"^\S+, (\w+) \S+, Schematron \S+$", rf"{specification}, \1 {version}, Schematron {schematron}", old), lambda old: old)


CATALOG = "src/EveryInvoice.Cli/RuleCatalog.cs"
CATALOG_FILE = re.compile(r'(?:new|French)\("(?P<path>[^"]+)",(?: "[^"]+",)?\s*"(?P<hash>[0-9a-f]{64})"\)')


def catalog_block(tree, start):
    """The last entry of RuleCatalog.cs that starts with the text, and the folder in its base address."""
    text = tree.read(CATALOG)
    begin = text.rfind(start)
    end = text.find("\n            }),\n", begin)
    base = re.compile(r'https://raw\.githubusercontent\.com/[^/"]+/[^/"]+/[0-9a-f]{40}/([^"]*)"').search(text, max(begin, 0))
    if begin < 0 or end < 0 or not base or base.start() > end:
        raise ByHand(f"`{CATALOG}`: no entry like `{start.strip()}`. The file was rewritten; eng/rules-update.py has to follow.")
    return text[begin:end + len("\n            }),\n")], base[1]


def catalog_paths(block, folder):
    return {m["path"]: os.path.normpath(folder + ("../" if m["path"] == "LICENSE" else "") + m["path"]) for m in CATALOG_FILE.finditer(block)}


def new_block(block, old, version, commit, hashes):
    block = CATALOG_FILE.sub(lambda m: m[0].replace(m["hash"], hashes[m["path"]]), block)
    return re.sub(r"(?<=/)[0-9a-f]{40}(?=/)", commit, block).replace(old, version)


def change_peppol(tree, version, commit, hashes):
    old = entry_of("peppol")["supported"]
    start = '        new("peppol-'
    block, _ = catalog_block(tree, start)
    if f'"peppol-{version}"' in tree.read(CATALOG):
        return
    tree.write(CATALOG, tree.read(CATALOG).replace(block, block + new_block(block, old, version, commit, hashes)))
    tree.edit("src/EveryInvoice.Cli/RuleSets.cs", rf'^ *new\("peppol-{re.escape(old)}".*\n',
              lambda m: m[0] + f'        new("peppol-{version}", "Peppol BIS Billing 3, release {version}", false, root => Unconditional(PeppolRules.Load(root, "{version}"))),\n')
    table_row(tree, r"Peppol BIS Billing 3 \(", lambda cell: f"{cell}, {version}", lambda cell: f"{cell}, `peppol-{version}`")


# Where the version of the French rules is named. Not docs/countries.md: its numbers were measured with one version.
FRENCH_FILES = ["src/EveryInvoice.Cli/RuleSets.cs", "src/EveryInvoice.Cli/Report.cs", "src/EveryInvoice.Rules.France/FrenchRules.cs",
                "tests/EveryInvoice.Validation.Tests/CommandLineTests.cs", "tests/EveryInvoice.Countries.Tests/RuleSetTests.cs",
                "docs/en/countries-and-rules.md", "docs/de/countries-and-rules.md"]


def change_france(tree, version, commit, hashes):
    old = entry_of("france")["supported"]
    block, _ = catalog_block(tree, "        new(FrenchId,")
    text = tree.read(CATALOG).replace(block, new_block(block, old, version, commit, hashes))
    tree.write(CATALOG, text)
    tree.edit(CATALOG, rf'(FrenchId = "fr-ctc-){re.escape(old)}"', lambda m: f'{m[1]}{version}"')
    for path in FRENCH_FILES:
        if old not in tree.read(path):
            raise ByHand(f"`{path}` does not name version {old}. eng/rules-update.py has to follow.")
        tree.write(path, tree.read(path).replace(old, version))


def change_poland(tree, version, commit, files):
    for name, data in files.items():
        tree.write(f"src/EveryInvoice.Rules.Poland/Schemas/{name}", data)
    tree.edit("src/EveryInvoice.Rules.Poland/Schemas/README.md", r"(ksef-docs, commit )[0-9a-f]{40}", lambda m: m[1] + commit)


# ---- looking and applying ----

def newest(entry):
    """(version, tag or commit) when the publisher has something newer, else None."""
    if "path" in entry:
        commit, identity, found = listing(entry["repository"], entry["path"])
        same = set(found) == set(entry["names"]) if "supported" not in entry else identity == entry["supported"]
        return None if same else (identity, commit)
    found = tags(entry["repository"], entry["tag"])
    if entry["supported"] not in found:
        raise ByHand(f"The supported version {entry['supported']} is not among the tags of https://github.com/{entry['repository']}.")
    version = max(found, key=order)
    return (version, found[version][1]) if order(version) > order(entry["supported"]) else None


def licences_unchanged(entry, commits):
    for path, known in entry["licences"].items():
        owner, name, file = path.split("/", 2)
        if hashlib.sha256(download(f"{owner}/{name}", commits[f"{owner}/{name}"], file)).hexdigest() != known:
            raise ByHand(f"The licence file of https://github.com/{owner}/{name} has changed. Read it first. If the files may still be "
                         f"used in the same way, put its new SHA-256 into {STATE} and start the job again.")


def rule_files(repository, commit, paths, root):
    return {name: expect_xml(path, download(repository, commit, path), root) for name, path in paths.items()}


def apply_en16931(tree, entry, version, commit):
    licences_unchanged(entry, {entry["repository"]: commit})
    change_en16931(tree, version, rule_files(entry["repository"], commit, EN_FILES, SCHEMATRON))
    return []


def apply_xrechnung(tree, entry, version, commit):
    # The build file of the configuration says which versions of the two rule sets belong to it.
    build = download(entry["repository"], commit, "build.xml").decode("utf-8", "replace")

    def value(name):
        match = re.search(rf'<property name="{re.escape(name)}"\s+value="(\d+(?:\.\d+)*)"', build, re.ASCII)
        if not match:
            raise ByHand(f"The build.xml of the configuration no longer names `{name}`.")
        return match[1]
    specification = value("xrechnung.version.major.minor") + "." + value("xrechnung.version.patch")
    schematron = value("xr.schematron.version.major.minor") + "." + value("xr.schematron.version.patch")
    en16931 = value("cen.rules.version")
    source = "itplr-kosit/xrechnung-schematron"
    schematron_tag, schematron_commit = tags(source, r"v(\d+(?:\.\d+)+)").get(schematron, (None, None))
    if not schematron_commit:
        raise ByHand(f"The configuration needs XRechnung Schematron {schematron}, which has no tag in https://github.com/{source}.")
    licences_unchanged(entry, {entry["repository"]: commit, source: schematron_commit})
    notes = [f"The day from which the rules apply is set to the day of the release, {version}. Compare it with the release notes, and correct `validFrom` in `GermanRules.cs` if they name another day."]
    if en16931 not in en_versions(tree):
        base = entry_of("en16931")
        found = tags(base["repository"], base["tag"])
        if en16931 not in found:
            raise ByHand(f"The configuration needs EN 16931 rules {en16931}, which have no tag.")
        apply_en16931(tree, base, en16931, found[en16931][1])
        if order(en16931) > order(base["supported"]):
            set_supported(tree, "en16931", en16931)
        notes.append(f"It needs the EN 16931 rules {en16931}, so they are added too.")
    # From the releases: in git both repositories have only templates, with places like @xrechnung.version@.
    files = {**released(entry["repository"], f"v{version}", f"xrechnung-{specification}-validator-configuration-{version}.zip", ["scenarios.xml"], SCENARIOS),
             **released(source, schematron_tag, f"xrechnung-{specification}-schematron-{schematron}.zip", DE_FILES, SCHEMATRON.split(" ")[0])}
    if re.search(rb"= '@[\w.]+@'", b"".join(files.values())):
        raise ByHand("The released files still have templates in their conditions.")
    before = re.search(r'xrechnung: "([\d.]+)"', tree.read("src/EveryInvoice.Rules.Germany/GermanRules.cs"))[1]
    change_xrechnung(tree, version, files, specification, schematron, en16931)
    if specification != before:
        notes.append(f"XRechnung itself changes from {before} to {specification}. The writer, the samples and the tables in the README files may need work that this script does not do.")
    return notes


def hashes_of(tree, entry, start, commit):
    """Checksums only: the files are looked at and thrown away, because they may not be passed on."""
    block, folder = catalog_block(tree, start)
    result = {}
    for name, path in catalog_paths(block, folder).items():
        data = download(entry["repository"], commit, path)
        if path.endswith((".sch", ".xsd")):
            expect_xml(path, data, SCHEMATRON if path.endswith(".sch") else SCHEMA)
        result[name] = hashlib.sha256(data).hexdigest()
    return result


def apply_peppol(tree, entry, version, commit):
    change_peppol(tree, version, commit, hashes_of(tree, entry, '        new("peppol-', commit))
    return ["Only addresses and checksums are added. The files stay with the publisher.",
            f"The new release can be chosen as `peppol-{version}`. The default does not change. On the day the release becomes mandatory, change the default in "
            "`RuleSets.cs`, `Report.cs` and `BelgianRules.cs`, and the section on Belgium in the guides."]


def apply_france(tree, entry, version, commit):
    licences_unchanged(entry, {entry["repository"]: commit})
    change_france(tree, version, commit, hashes_of(tree, entry, "        new(FrenchId,", commit))
    return ["Only addresses and checksums are changed. The files stay with the publisher.",
            f"The old version is no longer offered. Check from which day {version} applies before you merge.",
            "The numbers in `docs/countries.md` were measured with the version named there. They do not cover this one."]


def apply_poland(tree, entry, version, commit):
    licences_unchanged(entry, {entry["repository"]: commit})
    _, _, found = listing(entry["repository"], entry["path"])
    if set(found) != set(entry["names"]):
        raise ByHand("The list of schema files has changed: " + ", ".join(f"`{n}`" for n in sorted(set(found) ^ set(entry["names"])) if re.fullmatch(r"[\w()./ -]{1,100}", n))
                     + ". This may be a new version of the format, which needs changes in the code.")
    bundled = [name for name in entry["names"] if (ROOT / "src/EveryInvoice.Rules.Poland/Schemas" / name).exists()]
    change_poland(tree, version, commit, rule_files(entry["repository"], commit, {n: f"{entry['path']}/{n}" for n in bundled}, SCHEMA))
    return []


def apply(identity):
    entry = entry_of(identity)
    found = newest(entry)
    if not found:
        sys.exit(f"{entry['name']}: nothing newer than {entry['supported']}.")
    version, commit = found
    tree = Tree()
    notes = globals()["apply_" + identity](tree, entry, version, commit)
    set_supported(tree, identity, version)
    return entry, version, commit, notes, tree.save()


def command_list(_):
    found = []
    for entry in state()["sets"]:
        try:
            if new := newest(entry):
                found.append({"id": entry["id"], "version": new[0]})
        except ByHand:
            pass    # "by-hand" reports it
    print(json.dumps(found))


def command_by_hand(_):
    report = []
    for entry in state()["sets"]:
        try:
            if "tag" in entry:
                newest(entry)
        except ByHand as reason:
            report.append(f"- **{entry['name']}**: {reason}")
    for entry in state()["byHand"]:
        if newest(entry):
            address = f"https://github.com/{entry['repository']}/tree/HEAD/{entry['path']}"
            report.append(f"- **{entry['name']}**: [{entry['path']}]({address}) has changed. {entry['todo']} When it is done, update the entry in `{STATE}`.")
    if report:
        print("The weekly job found something that it cannot change by itself.\n")
        print("\n".join(report))


def command_apply(arguments):
    try:
        entry, version, _, notes, files = apply(arguments.id)
    except ByHand as reason:
        sys.exit(f"Nothing was changed. {reason}")
    print(f"{entry['name']}: {entry['supported']} -> {version}")
    print("\n".join([*(f"  {f}" for f in files), *notes]))


def command_check(_):
    fake, commit = b"<x/>", "0" * 40
    trials = {
        "en16931": lambda t: change_en16931(t, "99.0.0", dict.fromkeys(EN_FILES, fake)),
        "xrechnung": lambda t: change_xrechnung(t, "2099-01-31", dict.fromkeys(["scenarios.xml", *DE_FILES], fake), "9.0.0", "9.9.9", "99.0.0"),
        "peppol": lambda t: change_peppol(t, "99.0.0", commit, dict.fromkeys(catalog_paths(*catalog_block(t, '        new("peppol-')), commit)),
        "france": lambda t: change_france(t, "99.0.0", commit, dict.fromkeys(catalog_paths(*catalog_block(t, "        new(FrenchId,")), commit)),
        "poland": lambda t: change_poland(t, "0" * 12, commit, {}),
    }
    problems = []
    for identity, trial in trials.items():
        try:
            tree = Tree()
            trial(tree)
            set_supported(tree, identity, "99")
        except ByHand as reason:
            problems.append(f"{identity}: {reason}")
    if problems:
        sys.exit("The rules can no longer be updated by script:\n" + "\n".join(problems))
    print("OK: the script finds every place it has to change")


# ---- the result for the pull request ----

SAMPLES = {
    "ubl": '<Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"><cbc:CustomizationID xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">{0}</cbc:CustomizationID></Invoice>',
    "cii": '<rsm:CrossIndustryInvoice xmlns:rsm="urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100" xmlns:ram="urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100"><rsm:ExchangedDocumentContext><ram:GuidelineSpecifiedDocumentContextParameter><ram:ID>{0}</ram:ID></ram:GuidelineSpecifiedDocumentContextParameter></rsm:ExchangedDocumentContext></rsm:CrossIndustryInvoice>',
}
CEN = "urn:cen.eu:en16931:2017"
PROFILES = {
    "peppol": [(kind, CEN + "#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0") for kind in SAMPLES],
    "france": [(kind, profile) for kind in SAMPLES for profile in (CEN, CEN + "#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr")]
              + [("cii", "urn:factur-x.eu:1p0:basicwl"), ("cii", CEN + "#conformant#urn:factur-x.eu:1p0:extended")],
}


def run(arguments, minutes=20, **environment):
    """(success, output). Never raises, so that the pull request can show what went wrong."""
    try:
        done = subprocess.run(arguments, cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=minutes * 60,
                              env={**os.environ, "DOTNET_NOLOGO": "true", "DOTNET_CLI_TELEMETRY_OPTOUT": "true", **environment})
        return done.returncode == 0, done.stdout.decode("utf-8", "replace")
    except subprocess.TimeoutExpired as error:
        return False, (error.stdout or b"").decode("utf-8", "replace") + f"\nStopped after {minutes} minutes."


def load_fetched_rules(identity, version):
    """The files are not in the repository, so no test loads them. This does, in a folder that is deleted."""
    name = {"peppol": "peppol-", "france": "fr-ctc-"}[identity] + version
    program = next(ROOT.glob("src/*.Cli/bin/Release/*/*.Cli.dll"), None)
    if not program:
        return False, "The command line tool was not built."
    with tempfile.TemporaryDirectory() as folder:
        good, output = run(["dotnet", str(program), "rules", "fetch", name, "--yes"], EVERYINVOICE_RULES=folder)
        if not good:
            return False, output
        for number, (kind, profile) in enumerate(PROFILES[identity]):
            sample = pathlib.Path(folder, f"{number}.xml")
            sample.write_text(SAMPLES[kind].format(profile), encoding="utf-8")
            _, report = run(["dotnet", str(program), "validate", "--ruleset", name, str(sample)], EVERYINVOICE_RULES=folder)
            output += report
            # The nearly empty invoice must fail because of rules, not because they could not be loaded.
            if "Rules run:" not in report or "Rule errors:" not in report:
                return False, output
    return True, output


def run_tests(identity, version):
    solution = next(ROOT.glob("*.slnx"))
    release = ["--configuration", "Release"]
    results = [("Build", *run(["dotnet", "build", str(solution), *release]))]
    if results[0][1]:
        guides = str(next(ROOT.glob("samples/*/*.csproj")))
        # The guides show output of the tool that names rule versions. This writes the new output into them.
        run(["dotnet", "test", guides, *release, "--no-build"], UPDATE_DOCS="1")
        projects = [p for p in sorted([*ROOT.glob("tests/*/*.csproj"), *ROOT.glob("tests/Compat/Compat.Tests/*.csproj")])]
        for project in [*projects, pathlib.Path(guides)]:
            results.append((project.stem, *run(["dotnet", "test", str(project), *release, "--no-build"])))
        if identity in PROFILES:
            results.append(("Fetch the rules and load them", *load_fetched_rules(identity, version)))
        packed = [run(["dotnet", "pack", str(p), *release, "--no-build"]) for p in sorted(ROOT.glob("src/*/*.csproj"))]
        results.append(("Pack", all(good for good, _ in packed), "\n".join(text for good, text in packed if not good)))
        if results[-1][1]:
            results.append(("Contents of the packages", *run(["bash", "eng/check-packages.sh"])))
    return results


def fenced(text, limit=6000):
    """Output of a program inside a code block. It can hold texts of the publishers, so it must not end the block."""
    text = re.sub(r"\x1b\[[0-9;]*m", "", text)
    text = "".join(c for c in text if c in "\n\t" or c.isprintable()).replace("```", "'''").replace("~~~", "---")
    return "~~~~text\n" + ("[...]\n" + text[-limit:] if len(text) > limit else text).strip("\n") + "\n~~~~"


def body(entry, version, commit, notes, files, results):
    good = all(result[1] for result in results)
    lines = [f"The publisher has released **{entry['name']} {version}**. This repository had {entry['supported']}.",
             f"Source: https://github.com/{entry['repository']}/tree/{commit}", "",
             "**All tests passed.**" if good else "**Something failed. Do not merge this as it is.** The failures are below. Some may be expected, "
             "for example a test that compares with results of the former rules.", "",
             "| Step | Result |", "| --- | --- |"]
    for name, passed, output in results:
        counts = re.findall(r"Failed: +(\d+), Passed: +(\d+), Skipped: +(\d+)", output)
        detail = "; ".join(f"{p} passed, {f} failed, {s} skipped" for f, p, s in counts)
        lines.append(f"| {name} | {'passed' if passed else '**failed**'}{' (' + detail + ')' if detail else ''} |")
    lines += ["", "## Before you merge", "",
              *(f"- {note}" for note in notes),
              "- Read the release notes of the publisher.",
              "- Passing tests do not prove the same verdict as the official checker for the new version. `eng/oracle` makes that comparison.",
              "- GitHub does not start the normal build for a pull request made by a job. To start it, close this pull request and open it again.",
              "- To refuse this version, close the pull request. The job will not open it again for the same version.",
              "", "## Changed files", "", *(f"- `{file}`" for file in files)]
    for name, passed, output in results:
        if not passed:
            lines += ["", f"## Output of the failed step: {name}", "", fenced(output)]
    return "\n".join(lines) + "\n"


def command_result(arguments):
    folder = pathlib.Path(arguments.folder).resolve()
    folder.mkdir(parents=True, exist_ok=True)
    try:
        entry, version, commit, notes, files = apply(arguments.id)
    except ByHand as reason:
        entry = entry_of(arguments.id)
        (folder / "result.json").write_text(json.dumps({"id": arguments.id, "version": "", "state": "by-hand"}))
        (folder / "body.md").write_text(f"- **{entry['name']}**: there is a newer version, but the job could not put it in. {reason}\n", encoding="utf-8")
        print(reason)
        return
    results = run_tests(arguments.id, version)
    for name, good, output in results:
        print(f"{'passed' if good else 'FAILED'}  {name}" + ("" if good else "\n" + output[-4000:]))
    text = body(entry, version, commit, notes, files, results)
    good = all(result[1] for result in results)
    (folder / "result.json").write_text(json.dumps({"id": arguments.id, "version": version, "state": "passed" if good else "failed"}))
    (folder / "body.md").write_text(text[:60000], encoding="utf-8")
    git("-C", str(ROOT), "add", "--all", ".")
    (folder / "change.patch").write_bytes(subprocess.run(["git", "-C", str(ROOT), "diff", "--cached", "--binary", "HEAD"], check=True, stdout=subprocess.PIPE).stdout)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(required=True)
    identities = [entry["id"] for entry in state()["sets"]]
    for name, function in [("list", command_list), ("by-hand", command_by_hand), ("check", command_check), ("apply", command_apply), ("result", command_result)]:
        command = commands.add_parser(name)
        command.set_defaults(function=function)
        if name in ("apply", "result"):
            command.add_argument("id", choices=identities)
        if name == "result":
            command.add_argument("folder")
    arguments = parser.parse_args()
    arguments.function(arguments)


if __name__ == "__main__":
    main()
