#!/usr/bin/env python3
"""Compares two result files (one JSON object per line), the official checker's first.

  compare.py official.jsonl everyinvoice.jsonl [--show N]

Prints how many files have the same verdict, the same set of rule ids, the same findings (rule,
severity, place) and the same message texts, then groups the differences by cause.
Ids of format errors (cvc-*) are left out of the rule comparison: the two XML parsers split one
mistake into different numbers of errors. Files for which the official checker finds no scenario have
no findings to compare; they are counted apart. Exit code 0 only when verdicts, scenarios and rule ids
all agree.
"""
import argparse, collections, json, os, re, shutil


def read(path):
    with open(path, encoding='utf-8') as f:
        return {r['file']: r for r in map(json.loads, f)}


# Compiled files made with the older ISO skeleton write *:Name[namespace-uri()='...'][1] in place
# of Q{...}Name[1], and leave out namespaces for attributes.
def place(path):
    return re.sub(r"\*:([\w.-]+)\[namespace-uri\(\)='([^']*)'\]", r'Q{\2}\1', path or '')


def rules(r):
    # A rule without an id is called UNSPECIFIC by KoSIT and by everyinvoice.
    for f in r['findings']: f['id'] = f['id'] or 'UNSPECIFIC'
    return [f for f in r['findings'] if not (f['id'] or '').startswith(('cvc-', 'generic-error'))]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('official', nargs='?')
    a.add_argument('ours', nargs='?')
    a.add_argument('--show', type=int, default=3, help='example files per difference')
    a.add_argument('--rules-only', action='store_true', help='for run-oracle.sh xslt: ignore scenarios and format errors, the verdict is that of the rules')
    a.add_argument('--groups', type=int, default=40, help='most differences to list')
    a.add_argument('--skip-unmatched', action='store_true', help='leave out files without a scenario on both sides')
    a.add_argument('--keep', help='folder to copy files with a difference to')
    a.add_argument('--totals', help='file that collects the counts of several runs')
    a.add_argument('--print-totals', help='show such a file and stop')
    a = a.parse_args()
    if a.print_totals:
        with open(a.print_totals) as f:
            t = json.load(f)
        fired = t.pop('fired')
        print(', '.join('%s %d' % x for x in t.items()) + ', different rules fired %d' % len(fired))
        return
    official, ours = read(a.official), read(a.ours)
    same = collections.Counter()
    groups = collections.defaultdict(list)
    total = compared = missing = 0
    fired = collections.Counter()
    if a.rules_only:
        for r in list(official.values()) + list(ours.values()):
            r['scenario'], r['schemaValid'] = '', True
            r['valid'] = not any(f['severity'] in ('fatal', 'error') for f in rules(r))
    for name, x in official.items():
        y = ours.get(name)
        if y is None:
            groups['missing from second file'].append(name)
            missing += 1
            continue
        if a.skip_unmatched and x['scenario'] is None and y['scenario'] is None:
            continue
        total += 1
        if x['valid'] == y['valid']:
            same['verdict'] += 1
        else:
            groups['verdict %s instead of %s' % (y['valid'], x['valid'])].append(name)
        if x['scenario'] == y['scenario']:
            same['scenario'] += 1
        else:
            groups['scenario %s instead of %s' % (y['scenario'], x['scenario'])].append(name)
        if x['schemaValid'] != y['schemaValid'] and x['scenario'] is not None:
            groups['format check %s instead of %s' % (y['schemaValid'], x['schemaValid'])].append(name)
        # Without a scenario the official checker stops; everyinvoice goes on for information only.
        if x['scenario'] is None:
            continue
        compared += 1
        fx, fy = rules(x), rules(y)
        ix, iy = {f['id'] for f in fx}, {f['id'] for f in fy}
        fired.update(ix)
        same['rule ids'] += ix == iy
        for i in ix - iy:
            groups['%s not found' % i].append(name)
        for i in iy - ix:
            groups['%s found, but not by the official checker' % i].append(name)
        key = lambda f: (f['id'], f['severity'].replace('fatal', 'error'), place(f['location']))
        kx, ky = collections.Counter(map(key, fx)), collections.Counter(map(key, fy))
        same['findings'] += kx == ky
        if ix == iy and kx != ky:
            for k in {k[0] for k in (kx - ky) + (ky - kx)}:
                groups['%s at other places or severity' % k].append(name)
        text = lambda f: (f['id'], ' '.join(f['message'].split()))
        tx, ty = collections.Counter(map(text, fx)), collections.Counter(map(text, fy))
        same['messages'] += tx == ty
        if kx == ky and tx != ty:
            for k in {k[0] for k in tx - ty}:
                groups['%s with another text' % k].append(name)
    if a.keep:
        for n in {n for names in groups.values() for n in names}:
            shutil.copy(n, a.keep)
    if a.totals:
        t = {'files': 0, 'fired': {}}
        if os.path.exists(a.totals):
            with open(a.totals) as f:
                t = json.load(f)
        t['files'] += total
        t['findings compared'] = t.get('findings compared', 0) + compared
        for k in ('verdict', 'scenario', 'rule ids', 'findings', 'messages'):
            t['same ' + k] = t.get('same ' + k, 0) + same[k]
        t['valid for the official checker'] = t.get('valid for the official checker', 0) + sum(r['valid'] for r in official.values())
        for k, v in fired.items():
            t['fired'][k] = t['fired'].get(k, 0) + v
        with open(a.totals, 'w') as f:
            json.dump(t, f)
    print('%d files' % total)
    if compared != total:
        print('  %d without a scenario in the official result: no findings to compare' % (total - compared))
    for k in ('verdict', 'scenario', 'rule ids', 'findings', 'messages'):
        n = total if k in ('verdict', 'scenario') else compared
        print('  same %-9s %d of %d%s' % (k, same[k], n, '' if same[k] == n else '  (%d differ)' % (n - same[k])))
    print('  %d different rules fired in the official results' % len(fired))
    for title, names in sorted(groups.items(), key=lambda g: -len(g[1]))[:a.groups]:
        print('%6d  %s' % (len(names), title))
        for n in names[:a.show]:
            print('          ' + n)
    raise SystemExit(0 if same['verdict'] == same['scenario'] == total and same['rule ids'] == compared and not missing else 1)


if __name__ == '__main__':
    main()
