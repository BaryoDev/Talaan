#!/usr/bin/env python3
"""Generates invoices for comparing everyinvoice with the official checkers.

  generate.py --out DIR --count N [--seed S] [--first I] [--corpus LIST [--corpus-only]] [--kind valid|mixed|xsd|header]

Every file depends only on the seed and its number, so a run can be repeated and split into
parts (--first). About a third is meant to be valid. The rest gets one to three mistakes: wrong
sums, rounding edges, wrong codes, missing or doubled elements, odd number and date spellings,
broken VAT categories. The kind "header" leaves the amounts alone and changes what decides how a
file is read and which rules it gets: root, namespaces, profile id, comments, encodings. --corpus also mutates existing invoices (a file with one path per line).
Writes DIR/<number>.xml and DIR/list.txt. Standard library only.
"""
import argparse, base64, os, random, re
import xml.parsers.expat
from decimal import Decimal, ROUND_HALF_UP

D = Decimal
CENT = D('0.01')

UBL = {'': 'urn:oasis:names:specification:ubl:schema:xsd:%s-2',
       'cac': 'urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2',
       'cbc': 'urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2'}
CII = {'rsm': 'urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100',
       'ram': 'urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100',
       'udt': 'urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100',
       'qdt': 'urn:un:unece:uncefact:data:standard:QualifiedDataType:100'}

EN = 'urn:cen.eu:en16931:2017'
XR = EN + '#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0'
XR_EXT = XR + '#conformant#urn:xeinkauf.de:kosit:extension:xrechnung_3.0'
XR_CVD = XR + '#compliant#urn:xeinkauf.de:kosit:xrechnung:cvd_0.9'


class Raw:
    """Markup that is written as it is: comments, CDATA, processing instructions."""
    def __init__(self, text):
        self.text = text


class Node:
    __slots__ = ('name', 'attrs', 'children')

    def __init__(self, name, *children, **attrs):
        self.name = name
        self.attrs = {k: str(v) for k, v in attrs.items()}
        self.children = [c for c in children if c is not None]

    def write(self, out):
        out.append('<' + self.name)
        for k, v in self.attrs.items():
            out.append(' %s="%s"' % (k, esc(v).replace('"', '&quot;').replace('\n', '&#10;')))
        if not self.children:
            out.append('/>')
            return
        out.append('>')
        for c in self.children:
            if isinstance(c, Node):
                c.write(out)
            elif isinstance(c, Raw):
                out.append(c.text)
            else:
                out.append(esc(str(c)))
        out.append('</%s>' % self.name)

    def elements(self):
        return [c for c in self.children if isinstance(c, Node)]

    def walk(self, parent=None):
        yield self, parent
        for c in self.children:
            if isinstance(c, Node):
                yield from c.walk(self)

    def text(self):
        return ''.join(c for c in self.children if isinstance(c, str))


def esc(s):
    return s.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;')


def parse(path):
    root, stack = [None], []
    p = xml.parsers.expat.ParserCreate()
    p.buffer_text = True

    def start(name, attrs):
        n = Node(name)
        n.attrs = dict(attrs)
        if stack:
            stack[-1].children.append(n)
        else:
            root[0] = n
        stack.append(n)

    p.StartElementHandler = start
    p.EndElementHandler = lambda name: stack.pop()
    p.CharacterDataHandler = lambda d: stack[-1].children.append(d) if d.strip() else None
    with open(path, 'rb') as f:
        p.ParseFile(f)
    return root[0]


def cents(x):
    return x.quantize(CENT, ROUND_HALF_UP)


# The model ---------------------------------------------------------------------------------

CATEGORIES = {
    'S': [D(19), D(7), D('5.5'), D(20), D('10.7')], 'Z': [D(0)], 'E': [D(0)], 'AE': [D(0)], 'K': [D(0)],
    'G': [D(0)], 'O': [None], 'L': [D(7), D(0), D('9.5')], 'M': [D(4), D('0.5'), D(0)], 'B': [D(22)],
}
REASONS = {'E': 'vatex-eu-132', 'AE': 'vatex-eu-ae', 'K': 'vatex-eu-ic', 'G': 'vatex-eu-g', 'O': 'vatex-eu-o'}
UNITS = ['H87', 'C62', 'HUR', 'DAY', 'KGM', 'MTR', 'LTR', 'MON', 'KWH', 'XPP', 'EA', 'ZZ']


class Invoice:
    def __init__(self, r):
        self.r = r
        self.syntax = r.choice(['ubl', 'ubl', 'cn', 'cii', 'cii', 'cii'])
        self.profile = r.choice([XR] * 6 + [XR_EXT] * 2 + [XR_CVD] + [EN] * 2)
        if self.syntax == 'cn' and self.profile == XR_EXT:
            self.profile = XR
        self.number = 'RE-%05d' % r.randrange(99999)
        self.currency = r.choice(['EUR'] * 8 + ['USD', 'PLN', 'CHF'])
        self.type = (r.choice(['381', '381', '81']) if self.syntax == 'cn'
                     else r.choice(['380'] * 6 + ['326', '384', '389', '875', '877', '381' if self.syntax == 'cii' else '380']))
        y, m, d = r.randrange(2024, 2028), r.randrange(1, 13), r.randrange(1, 29)
        self.date = (y, m, d)
        self.due = (y, m, 28) if r.random() < .7 else None
        self.delivery = (y, m, max(1, d - 1)) if r.random() < .6 else None
        self.period = ((y, m, 1), (y, m, 28)) if r.random() < .4 else None
        self.reference = r.choice(['04011000-12345-34', 'Bestellung 7', '991-01234-44'])
        self.note = r.choice([None, 'Vielen Dank für Ihren Auftrag', 'Grüße & <Dank>'])
        self.terms = r.choice(['Zahlbar sofort', 'Netto 30 Tage', '#SKONTO#TAGE=14#PROZENT=2.00#\n',
                               '#SKONTO#TAGE=14#PROZENT=2.00#BASISBETRAG=252.94#\n', None])
        if self.terms is None and self.due is None:
            self.due = (y, m, 28)
        self.seller_vat = 'DE123456789'
        self.seller_tax = r.choice([None, None, '201/113/40209'])
        self.buyer_vat = r.choice([None, 'DE987654321', 'FR40303265045', 'ATU12345678', 'EL123456789', 'PL1234567890'])
        self.rep = r.random() < .08
        self.scheme = r.choice(['EM', '0204', '9930', '0088'])
        self.payment = r.choice(['58', '58', '30', '59', '48', '54', '10', '42', '1'])
        self.iban = r.choice(['DE75512108001245126199', 'DE02120300000000202051', 'FR7630006000011234567890189', 'DE12 5001 0517 0648 4898 90'])
        self.attachment = r.random() < .12
        self.make_lines()
        self.make_totals()

    def make_lines(self):
        r = self.r
        special = r.random()
        cats = (['S'] if special < .55 else [r.choice(list(CATEGORIES))] if special < .85
                else r.sample(['S', 'Z', 'E', 'AE', 'K', 'G', 'L', 'M'], 2))
        self.lines = []
        for i in range(r.choice([1, 1, 2, 3, 5, 9])):
            cat = r.choice(cats)
            qty = r.choice([D(1), D(2), D(10), D('0.5'), D('3.333'), D('1.2345'), D(r.randrange(1, 500)), D(-1), D('0')])
            price = r.choice([D(r.randrange(0, 1000000)) / 100, D(r.randrange(0, 10 ** 7)) / 10000, D('0.005'), D('19.99'), D(0)])
            base = r.choice([None] * 5 + [D(1), D(10), D(100), D(3)])
            allow = [(r.random() < .3, D(r.randrange(1, 2000)) / 100) for _ in range(r.choice([0, 0, 0, 1, 2]))]
            net = cents(qty * price / (base or D(1)))
            net += sum(a if charge else -a for charge, a in allow)
            self.lines.append(dict(id=str(i + 1), qty=qty, unit=r.choice(UNITS), price=price, base=base, allow=allow, net=net, cat=cat,
                                   rate=r.choice(CATEGORIES[cat]), name=r.choice(['Beratung', 'Schraube M8', 'Miete Büro', 'Käse']),
                                   period=self.period if r.random() < .15 else None, gross=r.random() < .3))
        self.allowances = []
        for _ in range(r.choice([0, 0, 0, 1, 2, 3])):
            cat = r.choice([l['cat'] for l in self.lines])
            rate = r.choice([l['rate'] for l in self.lines if l['cat'] == cat])
            charge = r.random() < .4
            code = r.choice(['FC', 'ABK'] if charge else ['95', '100']) if r.random() < .5 else None
            self.allowances.append(dict(charge=charge, amount=D(r.randrange(1, 5000)) / 100, cat=cat, rate=rate,
                                        base=D(1000) if r.random() < .3 else None, percent=D(10) if r.random() < .2 else None,
                                        reason=r.choice(['Fracht', 'Rabatt']), code=code))

    def make_totals(self):
        self.sum_lines = sum((l['net'] for l in self.lines), D(0))
        self.sum_allow = sum((a['amount'] for a in self.allowances if not a['charge']), D(0))
        self.sum_charge = sum((a['amount'] for a in self.allowances if a['charge']), D(0))
        groups = {}
        for l in self.lines:
            groups[(l['cat'], l['rate'])] = groups.get((l['cat'], l['rate']), D(0)) + l['net']
        for a in self.allowances:
            groups[(a['cat'], a['rate'])] = groups.get((a['cat'], a['rate']), D(0)) + (a['amount'] if a['charge'] else -a['amount'])
        self.vat = [dict(cat=c, rate=t, base=b, tax=cents(b * (t or D(0)) / 100), reason=REASONS.get(c)) for (c, t), b in groups.items()]
        self.net = self.sum_lines - self.sum_allow + self.sum_charge
        self.tax = sum((v['tax'] for v in self.vat), D(0))
        self.gross = self.net + self.tax
        self.paid = self.r.choice([None, None, None, D(10), D('0.00')])
        self.rounding = self.r.choice([None] * 6 + [D('0.01'), D('-0.02')])
        self.payable = self.gross - (self.paid or D(0)) + (self.rounding or D(0))

    # Mistakes in the model: the document stays well formed and usually fits the schema.
    def damage(self):
        r = self.r
        off = r.choice([D('0.01'), D('-0.01'), D('0.02'), D('0.005'), D(1), D('0.001'), D('1.01'), D('-1')])
        kind = r.randrange(20)
        if kind < 6:
            field = r.choice(['sum_lines', 'sum_allow', 'sum_charge', 'net', 'tax', 'gross', 'payable'])
            setattr(self, field, getattr(self, field) + off)
        elif kind < 8:
            if self.vat:
                r.choice(self.vat)[r.choice(['base', 'tax'])] += off
        elif kind == 8:
            if self.vat:
                r.choice(self.vat)['reason'] = r.choice([None, 'vatex-eu-ae', 'vatex-eu-x', 'VATEX-EU-O'])
        elif kind == 9:
            if self.vat:
                r.choice(self.vat)['rate'] = r.choice([D(0), D(19), D('19.0'), D('19.00'), None, D(7), D('-1')])
        elif kind == 10:
            r.choice(self.lines)['cat'] = r.choice(list(CATEGORIES) + ['X', 's', 'IC'])
        elif kind == 11:
            r.choice(self.lines)['rate'] = r.choice([None, D(0), D(19), D('19.000'), D(16)])
        elif kind == 12:
            r.choice(self.lines)['net'] += off
        elif kind == 13:
            self.seller_vat = r.choice([None, '123456789', 'XX123', 'EL999', 'de123456789', ''])
        elif kind == 14:
            self.buyer_vat = r.choice([None, 'QQ1', '1', 'GB123', 'XI123456789'])
        elif kind == 15:
            self.payment = r.choice(['', '99', '58', '59', '48', 'ZZZ', '0'])
        elif kind == 16:
            self.iban = r.choice(['', 'DE75512108001245126198', 'de75512108001245126199', 'DE00', 'X', 'DE7551210800124512619Ä', 'GB82WEST12345698765432'])
        elif kind == 17:
            self.currency = r.choice(['', 'eur', 'XXX', 'EURO', 'BGN', 'HRK'])
        elif kind == 18:
            if self.vat:
                self.vat.append(dict(r.choice(self.vat)))
        else:
            self.vat = self.vat[1:]


def dec(x):
    return format(x, 'f')


def iso(d):
    return '%04d-%02d-%02d' % d


# Writers -----------------------------------------------------------------------------------

def to_ubl(inv):
    cn = inv.syntax == 'cn'
    t = lambda name, value, **a: None if value is None else Node('cbc:' + name, str(value), **a)
    amt = lambda name, value: None if value is None else Node('cbc:' + name, dec(value), currencyID=inv.currency)
    n = lambda name, *c: Node('cac:' + name, *c)
    pct = lambda v: None if v is None else t('Percent', dec(v))
    vat = lambda: n('TaxScheme', t('ID', 'VAT'))
    country = lambda: n('Country', t('IdentificationCode', 'DE'))

    def allowance(charge, amount, reason, code=None, percent=None, base=None, cat=None):
        return n('AllowanceCharge', t('ChargeIndicator', 'true' if charge else 'false'), t('AllowanceChargeReasonCode', code),
                 t('AllowanceChargeReason', reason), None if percent is None else t('MultiplierFactorNumeric', dec(percent)),
                 amt('Amount', amount), amt('BaseAmount', base), cat)

    def category(name, cat, rate, *more):
        return n(name, t('ID', cat), pct(rate), *more, vat())

    seller = n('AccountingSupplierParty', n('Party', t('EndpointID', 'rechnung@seller.example', schemeID='EM'),
               n('PartyIdentification', t('ID', '549910')),
               n('PartyIdentification', t('ID', 'DE98ZZZ09999999999', schemeID='SEPA')) if inv.payment == '59' else None,
               n('PartyName', t('Name', 'Muster GmbH')),
               n('PostalAddress', t('StreetName', 'Hauptstr. 1'), t('CityName', 'Berlin'), t('PostalZone', '10115'), country()),
               None if inv.seller_vat is None else n('PartyTaxScheme', t('CompanyID', inv.seller_vat), vat()),
               None if inv.seller_tax is None else n('PartyTaxScheme', t('CompanyID', inv.seller_tax), n('TaxScheme', t('ID', 'FC'))),
               n('PartyLegalEntity', t('RegistrationName', 'Muster GmbH'), t('CompanyID', 'HRB 1')),
               n('Contact', t('Name', 'Frau Müller'), t('Telephone', '+49 30 12345'), t('ElectronicMail', 'mueller@seller.example'))))
    buyer = n('AccountingCustomerParty', n('Party', t('EndpointID', '04011000-1234512345-06', schemeID=inv.scheme),
              n('PostalAddress', t('StreetName', 'Weg 2'), t('CityName', 'Köln'), t('PostalZone', '50667'), country()),
              None if inv.buyer_vat is None else n('PartyTaxScheme', t('CompanyID', inv.buyer_vat), vat()),
              n('PartyLegalEntity', t('RegistrationName', 'Käufer AG'))))
    rep = (n('TaxRepresentativeParty', n('PartyName', t('Name', 'Vertreter')),
             n('PostalAddress', t('CityName', 'Bonn'), t('PostalZone', '53111'), country()),
             n('PartyTaxScheme', t('CompanyID', 'DE111111111'), vat())) if inv.rep else None)
    card = inv.payment in ('48', '54')
    means = n('PaymentMeans', t('PaymentMeansCode', inv.payment), t('PaymentID', 'RE-1'),
              n('CardAccount', t('PrimaryAccountNumberID', '123456'), t('NetworkID', 'VISA')) if card else None,
              n('PayeeFinancialAccount', t('ID', inv.iban), t('Name', 'Muster GmbH')) if inv.payment != '59' and not card else None,
              n('PaymentMandate', t('ID', 'M-1'), n('PayerFinancialAccount', t('ID', inv.iban))) if inv.payment == '59' else None)
    period = lambda p: n('InvoicePeriod', t('StartDate', iso(p[0])), t('EndDate', iso(p[1]))) if p else None
    delivery = (n('Delivery', t('ActualDeliveryDate', iso(inv.delivery)),
                  n('DeliveryLocation', n('Address', t('CityName', 'Ulm'), t('PostalZone', '89073'), country()))) if inv.delivery else None)
    total = n('TaxTotal', amt('TaxAmount', inv.tax), *[n('TaxSubtotal', amt('TaxableAmount', v['base']), amt('TaxAmount', v['tax']),
              category('TaxCategory', v['cat'], v['rate'], t('TaxExemptionReasonCode', v['reason']))) for v in inv.vat])
    money = n('LegalMonetaryTotal', amt('LineExtensionAmount', inv.sum_lines), amt('TaxExclusiveAmount', inv.net), amt('TaxInclusiveAmount', inv.gross),
              amt('AllowanceTotalAmount', inv.sum_allow) if inv.sum_allow else None, amt('ChargeTotalAmount', inv.sum_charge) if inv.sum_charge else None,
              amt('PrepaidAmount', inv.paid), amt('PayableRoundingAmount', inv.rounding), amt('PayableAmount', inv.payable))
    lines = [n('CreditNoteLine' if cn else 'InvoiceLine', t('ID', l['id']),
               t('CreditedQuantity' if cn else 'InvoicedQuantity', dec(l['qty']), unitCode=l['unit']),
               amt('LineExtensionAmount', l['net']), period(l['period']),
               *[allowance(c, a, 'Grund') for c, a in l['allow']],
               n('Item', t('Name', l['name']),
                 n('CommodityClassification', t('ItemClassificationCode', 'M1', listID='CVD')) if inv.profile == XR_CVD else None,
                 category('ClassifiedTaxCategory', l['cat'], l['rate']),
                 n('AdditionalItemProperty', t('Name', 'cva'), t('Value', 'other')) if inv.profile == XR_CVD else None),
               n('Price', amt('PriceAmount', l['price']), None if l['base'] is None else t('BaseQuantity', dec(l['base']), unitCode=l['unit']),
                 n('AllowanceCharge', t('ChargeIndicator', 'false'), amt('Amount', D('0.00')), amt('BaseAmount', l['price'])) if l['gross'] else None))
             for l in inv.lines]
    attachment = n('AdditionalDocumentReference', t('ID', 'Anlage 1'), n('Attachment', Node('cbc:EmbeddedDocumentBinaryObject',
                   base64.b64encode(b'%PDF-1.4 x').decode(), mimeCode='application/pdf', filename='a.pdf'))) if inv.attachment else None
    cvd = inv.profile == XR_CVD
    root = Node('CreditNote' if cn else 'Invoice',
                t('CustomizationID', inv.profile), t('ProfileID', 'urn:fdc:peppol.eu:2017:poacc:billing:01:1.0'), t('ID', inv.number),
                t('IssueDate', iso(inv.date)), t('DueDate', iso(inv.due)) if inv.due and not cn else None,
                t('CreditNoteTypeCode' if cn else 'InvoiceTypeCode', inv.type), t('Note', inv.note),
                t('DocumentCurrencyCode', inv.currency), t('BuyerReference', inv.reference), period(inv.period),
                n('BillingReference', n('InvoiceDocumentReference', t('ID', 'RE-0'))) if inv.type == '384' else None,
                n('OriginatorDocumentReference', t('ID', 'L-1')) if cvd and not cn else None,
                n('ContractDocumentReference', t('ID', 'V-1')) if cvd else None, attachment,
                n('OriginatorDocumentReference', t('ID', 'L-1')) if cvd and cn else None,
                seller, buyer, rep, delivery, means, n('PaymentTerms', t('Note', inv.terms)) if inv.terms else None,
                *[allowance(a['charge'], a['amount'], a['reason'], a['code'], a['percent'], a['base'],
                            category('TaxCategory', a['cat'], a['rate'])) for a in inv.allowances],
                total, money, *lines)
    root.attrs = {'xmlns': UBL[''] % ('CreditNote' if cn else 'Invoice'), 'xmlns:cac': UBL['cac'], 'xmlns:cbc': UBL['cbc']}
    return root


def to_cii(inv):
    t = lambda name, value, **a: None if value is None else Node('ram:' + name, str(value), **a)
    amt = lambda name, value, **a: None if value is None else Node('ram:' + name, dec(value), **a)
    n = lambda name, *c: Node('ram:' + name, *c)
    date = lambda name, d: None if d is None else n(name, Node('udt:DateTimeString', '%04d%02d%02d' % d, format='102'))
    pct = lambda v: None if v is None else t('RateApplicablePercent', dec(v))
    period = lambda p: None if p is None else n('BillingSpecifiedPeriod', date('StartDateTime', p[0]), date('EndDateTime', p[1]))
    cvd = inv.profile == XR_CVD

    def tax(cat, rate):
        return n('ApplicableTradeTax', t('TypeCode', 'VAT'), t('CategoryCode', cat), pct(rate))

    def allowance(charge, amount, reason, code=None, percent=None, base=None, cat=None, rate=None):
        return n('SpecifiedTradeAllowanceCharge', n('ChargeIndicator', Node('udt:Indicator', 'true' if charge else 'false')),
                 None if percent is None else t('CalculationPercent', dec(percent)), amt('BasisAmount', base), amt('ActualAmount', amount),
                 t('ReasonCode', code), t('Reason', reason),
                 n('CategoryTradeTax', t('TypeCode', 'VAT'), t('CategoryCode', cat), pct(rate)) if cat else None)

    address = lambda post, city: n('PostalTradeAddress', t('PostcodeCode', post), t('LineOne', 'Hauptstr. 1'), t('CityName', city), t('CountryID', 'DE'))
    registration = lambda number, scheme: None if number is None else n('SpecifiedTaxRegistration', t('ID', number, schemeID=scheme))
    seller = n('SellerTradeParty', t('ID', '549910'), t('Name', 'Muster GmbH'), n('SpecifiedLegalOrganization', t('ID', 'HRB 1')),
               n('DefinedTradeContact', t('PersonName', 'Frau Müller'), n('TelephoneUniversalCommunication', t('CompleteNumber', '+49 30 12345')),
                 n('EmailURIUniversalCommunication', t('URIID', 'mueller@seller.example'))), address('10115', 'Berlin'),
               n('URIUniversalCommunication', t('URIID', 'rechnung@seller.example', schemeID='EM')),
               registration(inv.seller_vat, 'VA'), registration(inv.seller_tax, 'FC'))
    buyer = n('BuyerTradeParty', t('Name', 'Käufer AG'), address('50667', 'Köln'),
              n('URIUniversalCommunication', t('URIID', '04011000-1234512345-06', schemeID=inv.scheme)), registration(inv.buyer_vat, 'VA'))
    rep = n('SellerTaxRepresentativeTradeParty', t('Name', 'Vertreter'), address('53111', 'Bonn'), registration('DE111111111', 'VA')) if inv.rep else None
    card = inv.payment in ('48', '54')
    means = n('SpecifiedTradeSettlementPaymentMeans', t('TypeCode', inv.payment),
              n('ApplicableTradeSettlementFinancialCard', t('ID', '123456')) if card else None,
              n('PayerPartyDebtorFinancialAccount', t('IBANID', inv.iban)) if inv.payment == '59' else None,
              n('PayeePartyCreditorFinancialAccount', t('IBANID', inv.iban), t('AccountName', 'Muster GmbH')) if inv.payment != '59' and not card else None)
    lines = []
    for l in inv.lines:
        base = None if l['base'] is None else Node('ram:BasisQuantity', dec(l['base']), unitCode=l['unit'])
        lines.append(n('IncludedSupplyChainTradeLineItem', n('AssociatedDocumentLineDocument', t('LineID', l['id'])),
                       n('SpecifiedTradeProduct', t('Name', l['name']),
                         n('ApplicableProductCharacteristic', t('Description', 'cva'), t('Value', 'other')) if cvd else None,
                         n('DesignatedProductClassification', t('ClassCode', 'M1', listID='CVD')) if cvd else None),
                       n('SpecifiedLineTradeAgreement', n('GrossPriceProductTradePrice', amt('ChargeAmount', l['price'])) if l['gross'] else None,
                         n('NetPriceProductTradePrice', amt('ChargeAmount', l['price']), base)),
                       n('SpecifiedLineTradeDelivery', Node('ram:BilledQuantity', dec(l['qty']), unitCode=l['unit'])),
                       n('SpecifiedLineTradeSettlement', tax(l['cat'], l['rate']), period(l['period']),
                         *[allowance(c, a, 'Grund') for c, a in l['allow']],
                         n('SpecifiedTradeSettlementLineMonetarySummation', amt('LineTotalAmount', l['net'])))))
    attachment = n('AdditionalReferencedDocument', t('IssuerAssignedID', 'Anlage 1'), t('TypeCode', '916'), Node('ram:AttachmentBinaryObject',
                   base64.b64encode(b'%PDF-1.4 x').decode(), mimeCode='application/pdf', filename='a.pdf')) if inv.attachment else None
    terms = n('SpecifiedTradePaymentTerms', t('Description', inv.terms), date('DueDateDateTime', inv.due),
              t('DirectDebitMandateID', 'M-1') if inv.payment == '59' else None) if inv.terms or inv.due else None
    settlement = n('ApplicableHeaderTradeSettlement', t('CreditorReferenceID', 'DE98ZZZ09999999999') if inv.payment == '59' else None,
                   t('PaymentReference', 'RE-1'), t('InvoiceCurrencyCode', inv.currency), means,
                   *[n('ApplicableTradeTax', amt('CalculatedAmount', v['tax']), t('TypeCode', 'VAT'), amt('BasisAmount', v['base']),
                       t('CategoryCode', v['cat']), t('ExemptionReasonCode', v['reason']), pct(v['rate'])) for v in inv.vat],
                   period(inv.period),
                   *[allowance(a['charge'], a['amount'], a['reason'], a['code'], a['percent'], a['base'], a['cat'], a['rate']) for a in inv.allowances],
                   terms,
                   n('SpecifiedTradeSettlementHeaderMonetarySummation', amt('LineTotalAmount', inv.sum_lines),
                     amt('ChargeTotalAmount', inv.sum_charge) if inv.sum_charge else None,
                     amt('AllowanceTotalAmount', inv.sum_allow) if inv.sum_allow else None, amt('TaxBasisTotalAmount', inv.net),
                     amt('TaxTotalAmount', inv.tax, currencyID=inv.currency), amt('RoundingAmount', inv.rounding), amt('GrandTotalAmount', inv.gross),
                     amt('TotalPrepaidAmount', inv.paid), amt('DuePayableAmount', inv.payable)),
                   n('InvoiceReferencedDocument', t('IssuerAssignedID', 'RE-0')) if inv.type == '384' else None)
    root = Node('rsm:CrossIndustryInvoice',
                Node('rsm:ExchangedDocumentContext', n('BusinessProcessSpecifiedDocumentContextParameter', t('ID', 'urn:fdc:peppol.eu:2017:poacc:billing:01:1.0')),
                     n('GuidelineSpecifiedDocumentContextParameter', t('ID', inv.profile))),
                Node('rsm:ExchangedDocument', t('ID', inv.number), t('TypeCode', inv.type), date('IssueDateTime', inv.date),
                     n('IncludedNote', t('Content', inv.note)) if inv.note else None),
                Node('rsm:SupplyChainTradeTransaction', *lines,
                     n('ApplicableHeaderTradeAgreement', t('BuyerReference', inv.reference), seller, buyer, rep,
                       n('ContractReferencedDocument', t('IssuerAssignedID', 'V-1')) if cvd else None,
                       n('AdditionalReferencedDocument', t('IssuerAssignedID', 'L-1'), t('TypeCode', '50')) if cvd else None, attachment),
                     n('ApplicableHeaderTradeDelivery', n('ShipToTradeParty', address('89073', 'Ulm')) if inv.delivery else None,
                       n('ActualDeliverySupplyChainEvent', date('OccurrenceDateTime', inv.delivery)) if inv.delivery else None), settlement))
    root.attrs = {'xmlns:' + k: v for k, v in CII.items()}
    return root


# Mistakes in the tree ----------------------------------------------------------------------

NUMBERS = ['', ' 1 ', '1.', '.5', '+1', '-0', '-0.00', '1e2', '1,5', '00012.50', '.', 'NaN', 'INF', '0.000', '100.001',
           '99999999999999999999999999999999', '0.' + '3' * 40, '12345678901234567890.12', '-5', '1 000', '\uff11', '0x10', '\n7\n',
           '--1', '100.10', '100.1', '100.100']
DATES = ['', '2025-02-30', '2024-02-29', '2025-1-1', '2025-01-01Z', '2025-01-01+02:00', '2025-01-01+14:01', '20250101', ' 2025-01-01 ',
         '0000-01-01', '-0001-01-01', '12025-01-01', '2025-01-01T00:00:00', '01.02.2025', '2025-13-01', '0024-01-01', '20251301',
         '2025011', '\uff12025-01-01']
CODES = ['', ' ', 'VAT', 'vat', 'S', 's ', 'E', 'O', 'DE', 'de', 'XX', 'EUR', '380', '381', '0088', 'EM', '102', '203', '610', 'ZZZ',
         'H87', 'ABK', '95', '916', '50', '130', 'EL', 'GR', 'true', 'false', '1', '0', 'VA', 'FC']
TEXTS = ['', ' ', 'x', 'Ünïcödé', '\u00a0', 'a' * 300, '\U0001f600', 'urn:x', 'http://exa mple.org/', 'https://example.org/a?b=c#d', '%zz',
         'a@b', '@', 'mail@x.de ', '#SKONTO#TAGE=14#PROZENT=2.00#', '#SKONTO#TAGE=14#PROZENT=2#\n', 'DE123', '\t\ttabs\t', 'line\nbreak',
         '12', EN, XR, XR_EXT]
BASE64 = ['', 'QUJD', 'QUI=', 'QUJ=', 'QQ==', 'QR==', 'QUJ', 'QU JD', '\nQUJD\n', 'QU*D', '====', 'Q===']
URIS = ['http://a b', '::', 'a:b:c', '%', '%4', '%41', 'x#y#z', '[', 'http://[::1]/', 'http://a:b/', '//', 'ä', '\\', 'urn:', 'urn:a',
        '1:a', '?', '#', 'http://a..b/', 'http://a_b/', 'http://1.2.3/', 'http://u@h:80/x', '//h:99999', 'http://a/[b]', 'http://', 'a%2Gb']


def damage_tree(r, root, xsd=False):
    """One random change somewhere in the document. Returns a short description."""
    pairs = [(n, p) for n, p in root.walk() if p is not None]
    if not pairs:
        return 'none'
    leaves = [(n, p) for n, p in pairs if not n.elements()]
    kind = r.randrange(19 if xsd else 15)
    n, p = r.choice(pairs)
    leaf = r.choice(leaves)[0]
    local = leaf.name.split(':')[-1]
    if kind < 3:
        p.children.remove(n)
        return 'remove ' + n.name
    if kind == 3:
        p.children.insert(p.children.index(n), n)
        return 'repeat ' + n.name
    if kind < 9:
        if re.search('Date', local):
            pool = DATES
        elif re.search('Amount|Percent|Quantity|Numeric', local):
            pool = NUMBERS
        elif 'BinaryObject' in local:
            pool = BASE64
        elif re.search('Code|ID$|Indicator', local):
            pool = CODES if r.random() < .8 else TEXTS
        else:
            pool = TEXTS
        value = r.choice(pool)
        leaf.children = [value] if value else []
        return 'set %s to %r' % (leaf.name, value[:40])
    if kind == 9:
        text = leaf.text()
        leaf.children = [r.choice([' ' + text, text + ' ', '\n  ' + text + '\n', text.lower(), text.upper(), text + '\u00a0'])]
        return 'respace ' + leaf.name
    if kind == 10:
        text = leaf.text()
        cut = r.randrange(len(text) + 1)
        leaf.children = [text[:cut], Raw(r.choice(['<!-- c -->', '<?pi x?>', '<![CDATA[]]>'])), text[cut:]]
        return 'split ' + leaf.name
    if kind == 11:
        with_attrs = [x for x, _ in pairs if x.attrs]
        if with_attrs:
            x = r.choice(with_attrs)
            key = r.choice(list(x.attrs))
            if r.random() < .3:
                del x.attrs[key]
                return 'drop attribute %s of %s' % (key, x.name)
            x.attrs[key] = r.choice(CODES)
            return 'attribute %s of %s' % (key, x.name)
    if kind == 12:
        i = r.randrange(len(p.children))
        j = p.children.index(n)
        p.children[i], p.children[j] = p.children[j], p.children[i]
        return 'swap in ' + p.name
    if kind == 13:
        same = [x for x, _ in leaves if x.name == leaf.name and x is not leaf]
        if same:
            leaf.children = list(r.choice(same).children)
            return 'copy value of ' + leaf.name
    if kind == 14:
        n.children = []
        return 'empty ' + n.name
    if kind == 15:
        x = r.choice(pairs)[0]
        x.attrs[r.choice(['schemeURI', 'listURI', 'uri', 'listSchemeURI', 'schemeDataURI'])] = r.choice(URIS)
        return 'uri attribute on ' + x.name
    if kind == 16:
        prefix = p.name.split(':')[0]
        known = 'ram:Name' if 'xmlns:ram' in root.attrs else 'cbc:Note'
        p.children.insert(r.randrange(len(p.children) + 1), Node(r.choice([prefix + ':Unknown' if ':' in p.name else 'Unknown', known])))
        return 'extra element in ' + p.name
    if kind == 17:
        root.attrs['xmlns:xsi'] = 'http://www.w3.org/2001/XMLSchema-instance'
        n.attrs[r.choice(['xsi:nil', 'xsi:type', 'xsi:schemaLocation'])] = r.choice(['true', 'false', 'xs:string', 'a b'])
        return 'xsi attribute on ' + n.name
    if kind == 18:
        p.children.insert(r.randrange(len(p.children) + 1), r.choice(['text', ' ', '\u00a0']))
        return 'text in ' + p.name
    return 'none'


# Changes around the header -------------------------------------------------------------------

PROFILES = [EN, XR, XR_EXT, XR_CVD]
OTHER_PROFILES = [EN + '#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0', 'urn:factur-x.eu:1p0:minimum', 'urn:factur-x.eu:1p0:basicwl',
                  EN + '#compliant#urn:factur-x.eu:1p0:basic', EN + '#conformant#urn:factur-x.eu:1p0:extended', XR + '.1', XR[:-1],
                  EN + '#compliant#urn:xoev-de:kosit:standard:xrechnung_2.3', EN.upper(), EN + ':', EN[:-1], 'x', 'urn:cen.eu:en16931:2017#', '']
SEPARATORS = ['<!-- c -->', '<!---->', '<!-- c --><!-- d -->', '<?p x?>', '<?p?>', '<![CDATA[]]>', ' ', '\n', '\t', '&#x20;', '&#13;', '&#xA0;', '&#x200B;',
              '<!-- c --> ', ' <?p x?>', '<x/>', '&amp;']
WRONG_ROOTS = ['Invoice', 'CreditNote', 'CrossIndustryInvoice', 'invoice', 'DebitNote', 'Order', 'CrossIndustryDocument', 'Faktura']
NAMESPACES = [UBL[''] % 'Invoice', UBL[''] % 'CreditNote', UBL[''] % 'Order', UBL['cac'], UBL['cbc'], *CII.values(), 'urn:x',
              'urn:oasis:names:specification:ubl:schema:xsd:Invoice-3', 'urn:ferd:CrossIndustryDocument:invoice:1p0',
              'urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:120', 'http://www.w3.org/2001/XMLSchema-instance']
MISC = ['<!-- c -->', '<?p x?>', '<?xml-stylesheet type="text/xsl" href="a.xsl"?>', '\n\n', '<!-- <Invoice> -->', '<!-- \u00e4\u20ac -->', '<?xmlx?>']
# What the declaration says, how the bytes are written, and what stands in front of them.
ENCODINGS = [('UTF-8', 'utf-8', b''), ('utf-8', 'utf-8', b'\xef\xbb\xbf'), ('Utf-8', 'utf-8', b''), (None, 'utf-8', b''), (None, 'utf-8', b'\xef\xbb\xbf'),
             ('UTF-16', 'utf-16-le', b'\xff\xfe'), ('UTF-16', 'utf-16-be', b'\xfe\xff'), ('utf-16', 'utf-16-le', b''), ('UTF-16LE', 'utf-16-le', b''),
             ('UTF-16BE', 'utf-16-be', b''), ('UTF-16BE', 'utf-16-be', b'\xfe\xff'), (None, 'utf-16-le', b'\xff\xfe'), (None, 'utf-16-be', b''),
             ('UTF-8', 'utf-16-le', b'\xff\xfe'), ('UTF-16', 'utf-8', b''), ('UTF-16', 'utf-8', b'\xef\xbb\xbf'),
             ('ISO-8859-1', 'latin-1', b''), ('iso-8859-1', 'latin-1', b''), ('latin1', 'latin-1', b''), ('ISO-8859-15', 'iso8859-15', b''),
             ('ISO-8859-2', 'iso8859-2', b''), ('windows-1252', 'cp1252', b''), ('Windows-1252', 'cp1252', b''), ('cp1252', 'cp1252', b''), ('windows-1250', 'cp1250', b''),
             ('IBM850', 'cp850', b''), ('US-ASCII', 'ascii', b''), ('US-ASCII', 'utf-8', b''), ('ISO-8859-1', 'utf-8', b''), ('ISO-8859-1', 'utf-8', b'\xef\xbb\xbf'),
             ('UTF-8', 'latin-1', b''), ('UTF-8', 'cp1252', b''), (None, 'latin-1', b''), ('UTF-32', 'utf-32-be', b''), ('UTF-32', 'utf-32-le', b'\xff\xfe\0\0'),
             ('UTF8', 'utf-8', b''), ('utf_8', 'utf-8', b''), ('', 'utf-8', b''), ('x y', 'utf-8', b''), ('nonsense', 'utf-8', b''), ('ISO-8859-16', 'utf-8', b'')]


def id_text(r):
    """The text of a profile id: usually a known one, often in pieces."""
    value = r.choice(PROFILES if r.random() < .8 else OTHER_PROFILES)
    if r.random() < .3:
        return [value]
    cuts = [len(EN), len(XR), 0, len(value), r.randrange(len(value) + 1), r.randrange(len(value) + 1)]
    out, last = [], 0
    for cut in sorted(r.sample(cuts, r.choice([1, 1, 1, 2, 3]))):
        if last <= cut <= len(value):
            out += [value[last:cut], Raw(r.choice(SEPARATORS))]
            last = cut
    if r.random() < .15:
        return out + [Raw('<![CDATA[%s]]>' % value[last:])]
    if r.random() < .1:
        return out + [value[last:], Raw(r.choice(SEPARATORS)), r.choice(PROFILES)]
    return out + [value[last:]]


def change_header(r, root):
    """One change of the profile id, the root, the namespaces or the attributes near them."""
    cii = 'xmlns:ram' in root.attrs
    ids = [(n, p) for n, p in root.walk() if n.name == ('ram:ID' if cii else 'cbc:CustomizationID') and p is not None
           and (not cii or p.name == 'ram:GuidelineSpecifiedDocumentContextParameter')]
    kind = r.randrange(16)
    if kind < 7 and ids:
        ids[0][0].children = id_text(r)
        return 'id'
    if kind < 9 and ids:
        n, p = ids[0]
        if kind == 7:
            other = Node(n.name, *id_text(r))
            if cii and r.random() < .5:
                other, n, p = Node(p.name, other), p, next(x for x, _ in root.walk() if p in x.children)
            p.children.insert(p.children.index(n) + r.choice([0, 1]), other)
            return 'second id'
        p.children.remove(n)
        if r.random() < .7:
            target = r.choice([p, root, r.choice([x for x, _ in root.walk() if x.elements()])])
            target.children.insert(r.randrange(len(target.children) + 1), n)
            return 'id elsewhere'
        return 'no id'
    if kind == 9 and ids:
        key, value = r.choice([('schemeID', 'x'), ('schemeURI', 'http://a'), ('foo', '1'), ('xml:lang', 'de'), ('xml:space', 'preserve'), ('xml:space', 'x'), ('xml:id', 'a'),
                               ('xsi:nil', 'true'), ('xsi:nil', 'false'), ('xsi:type', 'xs:string'), ('schemeVersionID', ''), ('xsi:foo', '1')])
        ids[0][0].attrs[key] = value
        if key.startswith('xsi'):
            root.attrs.update({'xmlns:xsi': 'http://www.w3.org/2001/XMLSchema-instance', 'xmlns:xs': 'http://www.w3.org/2001/XMLSchema'})
        return 'attribute on id'
    if kind == 10:
        name = r.choice(WRONG_ROOTS)
        root.name = root.name.split(':')[0] + ':' + name if ':' in root.name else name
        return 'root name'
    if kind == 11:
        key = r.choice([k for k in root.attrs if k.startswith('xmlns')] or ['xmlns'])
        root.attrs[key] = r.choice([root.attrs.get(key, '') + r.choice([' ', '/', '']), r.choice(NAMESPACES), ''])
        return 'namespace of ' + key
    if kind == 12:
        # The same document with other prefixes: must make no difference.
        old = r.choice([k for k in root.attrs if k.startswith('xmlns')] or ['xmlns'])
        prefix, new = old[6:], r.choice(['a', 'cbc2', 'ns0', '\u00e4', '_', 'xmlx', 'a.b-c'])
        for n, _ in list(root.walk()):
            if (n.name.split(':')[0] if ':' in n.name else '') == prefix:
                n.name = new + ':' + n.name.split(':')[-1]
        if 'xmlns:' + new not in root.attrs and old in root.attrs:
            root.attrs['xmlns:' + new] = root.attrs.pop(old)
        return 'other prefix'
    if kind == 13:
        n = r.choice([x for x, _ in root.walk()][:12])
        n.attrs[r.choice(['xmlns', 'xmlns:cbc', 'xmlns:ram', 'xmlns:q', 'xmlns:rsm', 'xmlns:xml'])] = r.choice(
            NAMESPACES + ['', 'http://www.w3.org/XML/1998/namespace'] + [v for k, v in root.attrs.items() if k.startswith('xmlns')] * 4)
        return 'namespace on ' + n.name
    if kind == 14:
        key, value = r.choice([('xsi:schemaLocation', 'urn:x a.xsd'), ('xsi:schemaLocation', 'a'), ('xsi:noNamespaceSchemaLocation', 'a.xsd'), ('xsi:type', 'x'), ('xsi:nil', 'true'),
                               ('xml:lang', 'de'), ('xml:lang', ''), ('version', '1'), ('xml:base', 'http://a'), ('id', 'x'), ('q:a', '1')])
        root.attrs[key] = value
        root.attrs['xmlns:xsi'] = 'http://www.w3.org/2001/XMLSchema-instance'
        if r.random() < .7:
            root.attrs['xmlns:q'] = 'urn:q'
        return 'attribute on root'
    root.children.insert(r.randrange(min(6, len(root.children)) + 1), Raw(r.choice(MISC + ['text', '\u00a0', '<![CDATA[]]>', '<![CDATA[ ]]>', '&#32;', '&#133;'])))
    return 'in root'


def make_header(r, corpus):
    if corpus and r.random() < .3:
        root = parse(r.choice(corpus))
    else:
        inv = Invoice(r)
        root = to_cii(inv) if inv.syntax == 'cii' else to_ubl(inv)
    for _ in range(r.choice([0, 1, 1, 1, 1, 2, 2, 3])):
        change_header(r, root)
    out = []
    root.write(out)
    text = ''.join(out)
    if r.random() < .15:
        text = r.choice(MISC) + text
    if r.random() < .15:
        text += r.choice(MISC + ['x', '&#32;', '<a/>', '\0'])
    name, codec, mark = r.choice(ENCODINGS) if r.random() < .5 else ENCODINGS[0]
    version = r.choice(['1.0'] * 12 + ['1.1', '1.1', '1.2', '2.0', '1', ''])
    if name is not None or r.random() < .5:
        parts = ['version="%s"' % version] + ([] if name is None else ['encoding="%s"' % name])
        if r.random() < .1:
            parts.append('standalone="%s"' % r.choice(['yes', 'no', 'YES', '']))
        if r.random() < .03:
            parts.reverse()
        declaration = '<?xml %s?>' % r.choice([' ', ' ', '  ', '\n']).join(parts)
        if r.random() < .2:
            declaration = declaration.replace('"', "'")
        text = (r.choice([' ', '\n', '<!-- c -->']) if r.random() < .03 else '') + declaration + r.choice(['', '\n', '\r\n']) + text
    if r.random() < .1:
        text = re.sub('\r?\n', r.choice(['\r\n', '\r', '\u0085', '\u2028']), text)
    return mark + text.encode(codec, r.choice(['xmlcharrefreplace', 'xmlcharrefreplace', 'replace']))


def make(seed, number, kind, corpus, share=.4):
    r = random.Random('%s/%s' % (seed, number))
    if kind == 'header':
        return make_header(r, corpus)
    if corpus and r.random() < share:
        root = parse(r.choice(corpus))
        mistakes = r.choice([1, 1, 1, 2, 3])
    else:
        inv = Invoice(r)
        plan = 0 if kind == 'valid' or r.random() < .35 else r.choice([1, 1, 2])
        mistakes = 0
        for _ in range(plan):
            if kind != 'xsd' and r.random() < .5:
                inv.damage()
            else:
                mistakes += 1
        root = to_cii(inv) if inv.syntax == 'cii' else to_ubl(inv)
    done = [damage_tree(r, root, kind == 'xsd') for _ in range(mistakes)]
    out = ['<?xml version="1.0" encoding="UTF-8"?>\n']
    root.write(out)
    out.append('\n<!-- %s -->' % ascii('; '.join(done)).replace('-', '_'))
    return ''.join(out).encode('utf-8')


def main():
    a = argparse.ArgumentParser()
    a.add_argument('--out', required=True)
    a.add_argument('--count', type=int, required=True)
    a.add_argument('--first', type=int, default=0)
    a.add_argument('--seed', default='1')
    a.add_argument('--kind', choices=['valid', 'mixed', 'xsd', 'header'], default='mixed')
    a.add_argument('--corpus')
    a.add_argument('--corpus-only', action='store_true', help='only change invoices of the corpus')
    a = a.parse_args()
    corpus = [l.strip() for l in open(a.corpus) if l.strip()] if a.corpus else []
    os.makedirs(a.out, exist_ok=True)
    with open(os.path.join(a.out, 'list.txt'), 'w') as names:
        for i in range(a.first, a.first + a.count):
            path = os.path.abspath(os.path.join(a.out, '%07d.xml' % i))
            with open(path, 'wb') as f:
                f.write(make(a.seed, i, a.kind, corpus, 1 if a.corpus_only else .4))
            names.write(path + '\n')


if __name__ == '__main__':
    main()
