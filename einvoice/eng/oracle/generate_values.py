#!/usr/bin/env python3
"""Writes single values for the comparison of value checks: generate_values.py COUNT SEED > in.tsv

Each line is an element name from tests/EveryInvoice.Validation.Tests/data/values.xsd, a tab and the
text in base64. Most values start from a plausible one and have a few characters changed.
"""
import base64, random, sys

NUMBERS = ['0', '1', '-1', '12.50', '1.', '.5', '.', '', '+7', '-0', '00012.340', '9' * 40, '-' + '9' * 40, '1.' + '0' * 30, '127', '128', '-128', '-129',
           '255', '256', '32767', '32768', '2147483647', '2147483648', '9223372036854775807', '9223372036854775808', '-9223372036854775808',
           '1e3', 'NaN', 'INF', '100', '99.999', '-1.5', '-1.49', '1234567890123456.78', '12345678901234567.8', '23.0', '1 2 3', 'true', '1,5', '--1', '+', '-']
DATES = ['2025-09-01', '2006-01-01', '2005-12-31', '2050-01-01', '2050-01-02', '2025-02-29', '2024-02-29', '1900-02-29', '2000-02-29', '0000-01-01', '0001-01-01',
         '-0001-02-29', '-0004-02-29', '12025-01-01', '02025-01-01', '2025-9-1', '2025-13-01', '2025-00-10', '2025-04-31', '2025-01-01Z', '2025-01-01+14:00',
         '2025-01-01-14:00', '2025-01-01+14:01', '2025-01-01+13:59', '2006-01-01Z', '2006-01-01+14:00', '2005-12-31-14:00', '2050-01-01-14:00', '2006-01-02+14:00', '2005-12-31+02:00']
TIMES = ['00:00:00', '24:00:00', '23:59:59', '24:00:01', '12:60:00', '12:00:60', '12:00', '12:00:00.', '12:00:00.123', '12:00:00.1230000000000001', '24:00:00.0', '12:00:00Z',
         '12:00:00+02:00', '10:00:00Z', '14:00:00', '13:59:59', '23:59:59.5', '23:59:59.49', '00:00:00Z', '00:00:00+14:00', '00:00:00-14:00', '7:00:00', '00:00:00.000']
YEARS = ['2025', '2006', '2005', '2050', '2051', '0000', '-0044', '12025', '02025', '25', '2025Z', '2006Z', '2006+14:00', '2005-14:00', '2050-14:00', '2050+01:00']
URIS = ['http://example.org/', 'http://', '//', 'http://a b', 'urn:a:b', 'urn:', ':', 'a:b', '1:a', 'http://a:b/', 'http://a:80/', 'http://a:99999/', 'http://[::1]/', 'http://[::g]/',
        '%41', '%4', '%', '#', '#a#b', '?a?b', '/a/../b', 'http://u:p@h/', 'http://a..b', 'http://a_b', 'http://1.2.3.4', 'http://1.2.3', 'http://999.1.1.1', '\\\\a', '{x}', 'ä', 'http://ä/',
        '[a]', 'a[b]', 'http:/a', 'http:a', 'http:?a', 'http:#a', '///a', '//a//b', 'http://-a/', 'http://a-/', 'http://a./', 'http://.a/', 'http://a:/', 'http://@/', 'http://a@/', 'mailto:a@b.c',
        'x+y.z-1:a', 'x_y:a', 'http://[1:2:3:4:5:6:7:8]/', 'http://[::1.2.3.4]:80', 'http://[1::2::3]', 'http://a$b', "http://a'b", 'a;b', 'http://a?b=c&d', '^', '`', '|', '~', 'a\x7f']
BASE64 = ['', 'QUJD', 'QUI=', 'QUJ=', 'QQ==', 'QR==', 'QUJ', 'QU JD', ' QUJD ', 'QUJD\n', 'QU*D', '====', 'Q===', 'QUJDREVG', 'QQ= =', 'QQ==QQ==', 'QU-_', 'QUJDQQ==', 'Q Q = =', 'QUJD  QUJD']
TEXTS = ['', ' ', 'a', 'abc', 'a.c', 'a\nc', 'a\rc', 'x', '^x$', '1234567890', '1234567890\n', '\u0661' * 10, 'A', 'B c', 'B  c', ' B c ', 'B\u00a0c', 'ab cd', '\u00a0', 'xyz', 'xyz\n', '\t', '  \n ',
         'de', 'de-DE', 'de_DE', 'x-1', '1-x', 'abcdefghi', 'a-', 'ä', 'été', '\U0001f600', '\U0001f600\U0001f600', '\U0001f600ab', 'a:b', 'a-b.c', '-a', '_a', '1a', 'a\u0301', '\u0301a', 'a\u20acb', 'a+b',
         'true', 'TRUE', '0', '1', '01', 'false ', 'a\u2028c', 'a\u0085c', 'a\u200bb', '\ufeffa', '\u3007', '\u00aa', '\u2160']
POOLS = {
    'decimal integer nonNegativeInteger positiveInteger negativeInteger long int short byte unsignedByte amount amountPattern range numberCode small either several': NUMBERS,
    'date dateFrom': DATES, 'time': TIMES, 'gYear year': YEARS, 'base64Binary bytes': BASE64, 'anyURI': URIS,
    'boolean string normalizedString token language digits line words names brief exact code': TEXTS,
}
ALPHABET = '0123456789' * 2 + '+-.:TZ/=% \t\n\r#?@[]AaBbc,_$&~\u00a0\u00e4\u0660\U0001f600'


def main():
    r = random.Random(sys.argv[2])
    names = [(n, pool) for keys, pool in POOLS.items() for n in keys.split()]
    names += [(n, None) for n in ('dateTime', 'dateTimeFrom', 'dateTimeLocal')] * 3 + [('anyURI', URIS)] * 4
    for _ in range(int(sys.argv[1])):
        name, pool = r.choice(names)
        value = r.choice(pool) if pool else r.choice(DATES).split('Z')[0][:10] + 'T' + r.choice(TIMES)
        for _ in range(r.choice([0, 0, 1, 1, 2, 4])):
            i = r.randrange(len(value) + 1)
            k = r.randrange(3)
            value = value[:i] + (r.choice(ALPHABET) if k else '') + value[i + (k != 1):]
        print(name + '\t' + base64.b64encode(value.encode()).decode())


if __name__ == '__main__':
    main()
