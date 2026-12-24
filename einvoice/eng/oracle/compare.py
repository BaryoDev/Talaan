#!/usr/bin/env python3
"""Compares two result files (one JSON object per line), the official checker's first.

  compare.py official.jsonl resibo.jsonl [--show N]

Prints how many files have the same verdict, the same set of rule ids, the same findings (rule,
severity, place) and the same message texts, then groups the differences by cause.
Ids of format errors (cvc-*) are left out of the rule comparison: the two XML parsers split one
mistake into different numbers of errors. Exit code 0 only when verdicts and rule ids all agree.
"""
import argparse, collections, json


def read(path):
    with open(path, encoding='utf-8') as f:
        return {r['file']: r for r in map(json.loads, f)}


def rules(r):
    return [f for f in r['findings'] if not (f['id'] or '').startswith('cvc-')]


def main():
    a = argparse.ArgumentParser()
    a.add_argument('official')
    a.add_argument('ours')
    a.add_argument('--show', type=int, default=3, help='example files per difference')
    a.add_argument('--groups', type=int, default=40, help='most differences to list')
    a.add_argument('--skip-unmatched', action='store_true', help='leave out files without a scenario on both sides')
    a = a.parse_args()
    official, ours = read(a.official), read(a.ours)
    same = collections.Counter()
    groups = collections.defaultdict(list)
    total = 0
    fired = collections.Counter()
    for name, x in official.items():
        y = ours.get(name)
        if y is None:
            groups['missing from second file'].append(name)
            continue
        if a.skip_unmatched and x['scenario'] is None and y['scenario'] is None:
            continue
        total += 1
        if x['valid'] == y['valid']:
            same['verdict'] += 1
        else:
            groups['verdict %s instead of %s' % (y['valid'], x['valid'])].append(name)
        if x['scenario'] != y['scenario']:
            groups['scenario %s instead of %s' % (y['scenario'], x['scenario'])].append(name)
        if x['schemaValid'] != y['schemaValid'] and x['scenario'] is not None:
            groups['format check %s instead of %s' % (y['schemaValid'], x['schemaValid'])].append(name)
        # Without a scenario the official checker stops; resibo goes on for information only.
        fx, fy = (rules(x), rules(y)) if x['scenario'] is not None else ([], [])
        ix, iy = {f['id'] for f in fx}, {f['id'] for f in fy}
        fired.update(ix)
        same['rule ids'] += ix == iy
        for i in ix - iy:
            groups['%s not found' % i].append(name)
        for i in iy - ix:
            groups['%s found, but not by the official checker' % i].append(name)
        key = lambda f: (f['id'], f['severity'].replace('fatal', 'error'), f['location'])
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
    print('%d files' % total)
    for k in ('verdict', 'rule ids', 'findings', 'messages'):
        print('  same %-9s %d of %d%s' % (k, same[k], total, '' if same[k] == total else '  (%d differ)' % (total - same[k])))
    print('  %d different rules fired in the official results' % len(fired))
    for title, names in sorted(groups.items(), key=lambda g: -len(g[1]))[:a.groups]:
        print('%6d  %s' % (len(names), title))
        for n in names[:a.show]:
            print('          ' + n)
    raise SystemExit(0 if same['verdict'] == same['rule ids'] == total else 1)


if __name__ == '__main__':
    main()
