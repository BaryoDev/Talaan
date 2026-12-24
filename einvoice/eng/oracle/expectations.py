#!/usr/bin/env python3
"""Checks the expectations written into the published test files.

  expectations.py split FILE_OR_FOLDER OUT       write one invoice per test into OUT
  expectations.py check OUT results.jsonl [--show N]

Two formats are understood. testSet files (EN 16931, Peppol) hold many small invoices, each with
a list of rules that must or must not fire. xmute files (XRechnung) are invoices with processing
instructions that say how to change the next element and which rule must react. OUT/index.json
keeps the expectations; OUT/<rule set>.txt lists the files for one --ruleset.
"""
import argparse, copy, json, os, re, sys
import xml.dom.minidom as dom

VEFA = 'http://difi.no/xsd/vefa/validator/1.0'


def rule_set(path, configuration):
    if configuration.startswith('tc434'):
        return 'cen-1.3.16' if '/xrechnung/' in path else 'cen-1.3.17'
    if configuration.startswith('peppolbis-en16931'):
        return 'peppol-3.0.22' if 'peppol-3.0.22' in path else 'peppol-3.1.0'
    return None


def elements(node, name=None):
    return [c for c in node.childNodes if c.nodeType == c.ELEMENT_NODE and (name is None or c.localName == name)]


def text(node):
    return ''.join(c.data for c in node.childNodes if c.nodeType in (c.TEXT_NODE, c.CDATA_SECTION_NODE)).strip()


def standalone(element):
    """A new document with a copy of the element; takes over namespaces declared further out."""
    result = dom.Document()
    root = result.importNode(element, True)
    outer = element.parentNode
    while outer is not None and outer.nodeType == outer.ELEMENT_NODE:
        for name, value in outer.attributes.items():
            if name.startswith('xmlns') and not root.hasAttribute(name):
                if name == 'xmlns' and value == VEFA and element.prefix is None:
                    continue
                root.setAttribute(name, value)
        outer = outer.parentNode
    result.appendChild(root)
    return result


def test_set(path, document):
    root = document.documentElement
    rules = rule_set(path, root.getAttribute('configuration'))
    if rules is None:
        return
    outer = [text(s) for a in elements(root, 'assert') for s in elements(a, 'scope')]
    for test in elements(root, 'test'):
        expect, scope = [], list(outer)
        invoice = None
        for part in elements(test):
            if part.namespaceURI == VEFA and part.localName == 'assert':
                for e in elements(part):
                    if e.localName == 'scope':
                        scope.append(text(e))
                    elif e.localName in ('success', 'error', 'warning', 'fatal'):
                        expect.append([e.localName, text(e), int(e.getAttribute('number') or 0)])
            else:
                invoice = part
        if invoice is not None:
            yield rules, standalone(invoice), expect


def xmute(path, document):
    found = []

    def walk(node):
        for c in node.childNodes:
            if c.nodeType == c.PROCESSING_INSTRUCTION_NODE and c.target == 'xmute':
                target = c.nextSibling
                while target is not None and target.nodeType != target.ELEMENT_NODE:
                    target = target.nextSibling
                if target is not None:
                    found.append((dict(re.findall(r'([\w-]+)\s*=\s*"([^"]*)"', c.data)), target))
            elif c.nodeType == c.ELEMENT_NODE:
                walk(c)

    walk(document)
    prefixes = {'xrubl', 'xrcii', 'cenubl', 'cencii'}
    for options, target in found:
        expect = []
        for key, kind in (('schematron-valid', 'success'), ('schematron-invalid', 'error')):
            for item in options.get(key, '').split():
                prefix, _, rule = item.partition(':')
                if prefix in prefixes and rule not in ('', 'all'):
                    expect.append([kind if kind == 'success' else 'any', rule, 0])
        for change in changes(options, target):
            undo = change()
            copied = standalone(document.documentElement)
            undo()
            yield 'xrechnung', copied, expect


def changes(options, target):
    attribute = options.get('attribute')
    mutator = options.get('mutator')

    def set_text(value):
        def apply():
            if attribute:
                old = target.getAttribute(attribute)
                target.setAttribute(attribute, value)
                return lambda: target.setAttribute(attribute, old)
            saved = list(target.childNodes)
            for c in saved:
                target.removeChild(c)
            if value:
                target.appendChild(target.ownerDocument.createTextNode(value))

            def undo():
                for c in list(target.childNodes):
                    target.removeChild(c)
                for c in saved:
                    target.appendChild(c)
            return undo
        return apply

    def remove():
        if attribute:
            old = target.getAttribute(attribute)
            target.removeAttribute(attribute)
            return lambda: target.setAttribute(attribute, old)
        parent, after = target.parentNode, target.nextSibling
        parent.removeChild(target)
        return lambda: parent.insertBefore(target, after)

    if mutator == 'identity':
        yield lambda: (lambda: None)
    elif mutator == 'empty':
        yield set_text('')
    elif mutator == 'remove':
        yield remove
    elif mutator == 'code':
        for value in options.get('values', '').split(options.get('separator', ',')):
            yield set_text(value.strip())
    elif mutator == 'whitespace':
        yield set_text('\n \t ' + (target.getAttribute(attribute) if attribute else text(target)) + ' \n')
    else:
        print('unknown mutator', options, file=sys.stderr)


def split(source, out):
    os.makedirs(out, exist_ok=True)
    index, lists = {}, {}
    paths = [source] if os.path.isfile(source) else sorted(os.path.join(d, f) for d, _, files in os.walk(source) for f in files if f.endswith('.xml'))
    for path in paths:
        try:
            document = dom.parse(path)
        except Exception as e:
            print(path, e, file=sys.stderr)
            continue
        cases = test_set if document.documentElement.namespaceURI == VEFA else xmute
        for number, (rules, invoice, expect) in enumerate(cases(path, document), 1):
            name = os.path.abspath(os.path.join(out, '%05d.xml' % (len(index) + 1)))
            with open(name, 'wb') as f:
                f.write(invoice.toxml('utf-8'))
            index[name] = {'source': path, 'test': number, 'rules': rules, 'expect': expect}
            lists.setdefault(rules, []).append(name)
    with open(os.path.join(out, 'index.json'), 'w') as f:
        json.dump(index, f, indent=1)
    for rules, names in lists.items():
        with open(os.path.join(out, rules + '.txt'), 'w') as f:
            f.write('\n'.join(names) + '\n')
        print(rules, len(names), 'invoices')


def check(out, results, show):
    with open(os.path.join(out, 'index.json')) as f:
        index = json.load(f)
    met = failed = 0
    problems = []
    for r in map(json.loads, open(results, encoding='utf-8')):
        case = index[r['file']]
        for kind, rule, number in case['expect']:
            hits = [f['severity'] for f in r['findings'] if f['id'] == rule]
            if kind == 'success':
                good = not hits
            elif kind == 'any':
                good = bool(hits)
            else:
                wanted = [h for h in hits if (h == 'warning') == (kind == 'warning')]
                good = len(wanted) == number if number else bool(wanted)
            met += good
            failed += not good
            if not good:
                problems.append('%s test %d: %s %s%s, fired: %s' % (case['source'], case['test'], kind, rule, ' x%d' % number if number else '', hits or 'no'))
    print('%s: %d of %d expectations met' % (os.path.basename(results), met, met + failed))
    for p in problems[:show]:
        print('  ' + p)


if __name__ == '__main__':
    a = argparse.ArgumentParser()
    a.add_argument('action', choices=['split', 'check'])
    a.add_argument('source')
    a.add_argument('out')
    a.add_argument('--show', type=int, default=20)
    a = a.parse_args()
    split(a.source, a.out) if a.action == 'split' else check(a.source, a.out, a.show)
