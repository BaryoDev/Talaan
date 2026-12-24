#!/usr/bin/env python3
"""Checks what is inside the packages. Called by check-packages.sh: <src folder> <package folder> <version>."""
import io
import pathlib
import re
import sys
import zipfile

LICENCES = {
    "EveryInvoice.Rules.EN16931": "EUPL-1.2",
    "EveryInvoice.Rules.Poland": "Apache-2.0 AND MIT",
    "EveryInvoice.Cli": "Apache-2.0 AND EUPL-1.2 AND MIT",
}
REQUIRED = {
    "EveryInvoice": ["LICENSE.txt", "NOTICE"],
    "EveryInvoice.Pdf": ["LICENSE.txt", "NOTICE"],
    "EveryInvoice.Rules.EN16931": ["LICENSE.txt", "NOTICE.txt"],
    "EveryInvoice.Rules.Germany": ["LICENSE.txt", "NOTICE.txt"],
    "EveryInvoice.Rules.FacturX": ["LICENSE.txt", "NOTICE.txt"],
    "EveryInvoice.Rules.Poland": ["licenses/FA3-schema-MIT.txt"],
    "EveryInvoice.Cli": ["licenses/EveryInvoice/NOTICE", "licenses/EveryInvoice.Rules.EN16931/LICENSE.txt", "licenses/EveryInvoice.Rules.EN16931/NOTICE.txt",
                   "licenses/EveryInvoice.Rules.Germany/LICENSE.txt", "licenses/EveryInvoice.Rules.Germany/NOTICE.txt",
                   "licenses/EveryInvoice.Rules.FacturX/LICENSE.txt", "licenses/EveryInvoice.Rules.FacturX/NOTICE.txt",
                   "licenses/EveryInvoice.Rules.Poland/FA3-schema-MIT.txt"],
}
# Everything a package may contain. Test data, sample invoices, PDF files and rule files outside an assembly are not in here.
ALLOWED = re.compile(r"(lib/[\w.]+/EveryInvoice[\w.]*\.(dll|xml)|tools/net8\.0/any/(\w[\w.-]*\.(dll|deps\.json|runtimeconfig\.json)|EveryInvoice[\w.]*\.(pdb|xml)|DotnetToolSettings\.xml)"
                     r"|tools/net8\.0/any/runtimes/.+\.dll|README\.md|LICENSE\.txt|NOTICE(\.txt)?|licenses/[\w./-]+|EveryInvoice[\w.]*\.nuspec"
                     r"|_rels/\.rels|\[Content_Types\]\.xml|package/services/.+)")
# Rule files that may be redistributed, by their paths in the zip inside the assembly.
RULE_FOLDERS = {
    "EveryInvoice.Rules.EN16931.dll": re.compile(r"(\d+(\.\d+)+|schemas)/"),
    "EveryInvoice.Rules.Germany.dll": re.compile(r"\d{4}-\d\d-\d\d/"),
    "EveryInvoice.Rules.FacturX.dll": re.compile(r"(2\.5\.2_1\.09\.2|2\.6_1\.10\.0)/(xsd/\w+|schematron)/FACTUR-X_[\w-]+\.(xsd|sch|xml)"),
}
RESTRICTED = re.compile(r"(PEPPOL-EN16931-(UBL|CII)\.sch|CEN-EN16931-(UBL|CII)\.sch|BR-FR-Flux2-Schematron-\w+\.sch|Factur-X_\w+\.(sch|xsd)|EXTENDED-CTC-FR-\w+\.sch)")
SCHEMATRON = "http://purl.oclc.org/dsdl/schematron"


def rule_files(assembly):
    """Names and contents of the files in the zip that is embedded in an assembly."""
    end = assembly.rfind(b"PK\x05\x06")
    if end < 0:
        return []
    with zipfile.ZipFile(io.BytesIO(assembly[: end + 22])) as inner:
        return [(name, inner.read(name)) for name in inner.namelist()]


def check(project, path, problems):
    def problem(text):
        problems.append(f"{path.name}: {text}")

    with zipfile.ZipFile(path) as package:
        names = package.namelist()
        for name in names:
            if not ALLOWED.fullmatch(name):
                problem(f"unexpected file {name}")
        for name in ["README.md", *REQUIRED.get(project, [])]:
            if name not in names:
                problem(f"{name} is missing")
            elif len(package.read(name)) < 200:
                problem(f"{name} is nearly empty")
        nuspec = package.read(f"{project}.nuspec").decode("utf-8")
        licence = re.search(r'<license type="expression">(.*?)</license>', nuspec)
        if not licence or licence[1] != LICENCES.get(project, "Apache-2.0"):
            problem(f"licence is {licence and licence[1]}, expected {LICENCES.get(project, 'Apache-2.0')}")
        if "<readme>README.md</readme>" not in nuspec:
            problem("the nuspec names no readme")
        if not re.search(r"<description>.{40,}</description>", nuspec, re.S):
            problem("no description")
        for name in names:
            file = name.rsplit("/", 1)[-1]
            if not (file.startswith("EveryInvoice") and file.endswith(".dll")):
                continue
            assembly = package.read(name)
            rules = rule_files(assembly)
            if file in RULE_FOLDERS:
                if not any(rule.endswith(".sch") for rule, _ in rules):
                    problem(f"{file} holds no rule files")
                for rule, _ in rules:
                    if not RULE_FOLDERS[file].match(rule) or RESTRICTED.search(rule):
                        problem(f"{file} holds {rule}, which is not on the list of files that may be passed on")
            elif rules:
                problem(f"{file} holds files: {[rule for rule, _ in rules][:3]}")
            # A schema or rule file that was embedded as it is, not in the zip.
            if re.search(rb"<(\w+:)?schema[^>]*" + SCHEMATRON.encode(), assembly):
                problem(f"{file} holds a Schematron file outside the zip")
            if file.startswith(("EveryInvoice.Rules.France", "EveryInvoice.Rules.Belgium")) and len(assembly) > 100_000:
                problem(f"{file} has {len(assembly)} bytes, too many for a package without rule files")


def main():
    source, folder, version = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), sys.argv[3]
    problems = []
    projects = sorted(p.stem for p in source.glob("*/*.csproj"))
    for project in projects:
        path = folder / f"{project}.{version}.nupkg"
        if path.exists():
            check(project, path, problems)
            print(f"{path.name}  {path.stat().st_size // 1024} KB")
        else:
            problems.append(f"{path.name}: not there")
    expected = {f"{project}.{version}.nupkg" for project in projects}
    problems += [f"{p.name}: belongs to no project" for p in folder.glob(f"*.{version}.nupkg") if p.name not in expected]
    if problems:
        sys.exit("\n".join(problems))


if __name__ == "__main__":
    main()
