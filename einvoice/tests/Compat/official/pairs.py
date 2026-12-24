# Helper of valid-stays-valid.sh.
#   pairs.py lists <work> old|new   lists of the files to check
#   pairs.py table <work>           the result
import collections, json, os, sys

work = sys.argv[2]
index = [line.rstrip("\n").split("\t") for line in open(work + "/pairs/index.txt", encoding="utf-8")]
changed = {row[0]: row for row in index if row[1] != "same"}


def kind(file):
    """schema, kosit or None if there is no official check for this version"""
    version, profile = file.split(".")[1:3]
    if profile == "XRechnung":
        return "kosit"
    # XRechnung 1 is no longer in the KoSIT rules, EReporting has no published schema of its own
    return "schema" if profile in ("Minimum", "BasicWL", "Basic", "Comfort", "Extended") else None


def verdicts(side):
    result = {}
    for line in open("%s/%s.schema.tsv" % (work, side), encoding="utf-8"):
        file, verdict, messages = line.rstrip("\n").split("\t")
        result[file] = (verdict == "valid", messages)
    for line in open("%s/%s.kosit.jsonl" % (work, side), encoding="utf-8"):
        row = json.loads(line)
        errors = [f["id"] or "" for f in row["findings"] if f["severity"] == "error"]
        result[os.path.basename(row["file"])] = (row["valid"], " | ".join(errors) or row["error"] or "")
    return result


if sys.argv[1] == "lists":
    side = sys.argv[3]
    keep = {file for file, (valid, _) in verdicts("old").items() if valid} if side == "new" else changed
    for check in ("schema", "kosit"):
        with open("%s/%s.%s.txt" % (work, side, check), "w") as out:
            for file in changed:
                if kind(file) == check and file in keep:
                    out.write("%s/pairs/%s/%s\n" % (work, side, file))
else:
    old, new = verdicts("old"), verdicts("new")
    total = collections.Counter(); same = collections.Counter(); fixed = collections.Counter(); valid = collections.Counter(); broken = []
    rules = collections.defaultdict(list)
    for file, rule, key in index:
        name = "/".join(file.split(".")[1:4])
        total[name] += 1
        if rule == "same":
            same[name] += 1
        elif kind(file) is None:
            continue
        elif old[file][0]:
            valid[name] += 1
            for r in rule.split(","):
                rules[r.strip()].append((file, len(rule.split(",")), key))
            if not new[file][0]:
                broken.append((file, rule, key, new[file][1]))
    print("%-32s %9s %9s %14s %14s" % ("output", "documents", "identical", "was valid,", "was invalid,"))
    print("%-32s %9s %9s %14s %14s" % ("", "", "", "changed", "changed"))
    for name in sorted(total):
        other = total[name] - same[name] - valid[name]
        print("%-32s %9d %9d %14d %14d" % (name, total[name], same[name], valid[name], other))
    print("\nRules that changed valid documents (documents, only this rule, example)")
    for r, files in sorted(rules.items(), key=lambda i: -len(i[1])):
        example = min(files, key=lambda f: f[1])
        print("%6d %6d  %s  (%s: %s)" % (len(files), sum(1 for f in files if f[1] == 1), r, example[0], example[2]))
    print("\nValid before, invalid now: %d" % len(broken))
    for row in broken[:50]:
        print("  " + "\t".join(row))
    sys.exit(1 if broken else 0)
