import unittest
from extract_items import parse_inline_tax_products, parse_tax_price_first_products, aggregate_duplicates


def rows(lines):
    return [[{'text': line}] for line in lines]


INLINE_1 = ['169 <ПРИХОД',
    'ШТ. СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ НДС:22% 79.99 159.98',
    'ШТ. ЛАПША 51 САМЯНГ СО ВК Ж НДС:10% 209.99 209.99',
    'ШТ.СМ+]5067 КОКТЕЙЛЬ ЧУДО М НДС:10% 169.99 169.99',
    'БАНКОВСКИЕ ОПЛАТЫ', 'ИТОГО К ОПЛАТЕ -539.96', 'БЕЗНАЛИЧНЫМИ =539.96', 'РН ККТ 0000000000000000']
INLINE_2 = ['KASCOBЫЙ ЧEK № 154 <ПРИХОД',
    'IT СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ НДС:22% 89.99 1 89.99',
    'WT. СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ НДС:22% 89.99 1 89.99',
    'WT. ХАЧАПУРИ С СЫРОМ О.08КГ НДС:10% 52.99 52.99',
    'WT. ЛАПША SAMYANG BULDAK HAC: 10% 189.99 189.99',
    'WT. ЛАПША САМЯНГ СО ВК Ж НДС: 10% 199.99 1 199.99',
    'ИТОГО К ОПЛАТЕ =622.95', 'БЕЗНАЛИЧНЫМИ =622.95', 'РН ККТ 0000000000000000']
PRICE_FIRST = ['НДС 22 36396 68РH С04H0Я ЗНEРГИЯ 0.449 103.89-207.-207.78',
    'НДС 10% 19320 Колбаски Кабанос КУрица 89.99*1T.-89.90',
    'НДС 10% 29581 Колбаски Дымчики 70г 76.99*1WT.-76.99',
    'ИТОГ 374.76', 'БЕЗНАЛИЧНЫМИ 374.76', 'КОССВВЫЙ ЧЕК', 'РН ККТ 0000000000000000']


class TaxProductTests(unittest.TestCase):
    def test_inline_missing_quantity(self):
        items = parse_inline_tax_products(rows(INLINE_1))
        self.assertEqual([(i['quantity'], i['total']) for i in items], [(2,159.98),(1,209.99),(1,169.99)])

    def test_inline_duplicates(self):
        items = aggregate_duplicates(parse_inline_tax_products(rows(INLINE_2)))
        self.assertEqual([i['total'] for i in items], [179.98,52.99,189.99,199.99])

    def test_price_first_damage(self):
        items = parse_tax_price_first_products(rows(PRICE_FIRST))
        self.assertEqual([i['total'] for i in items], [207.78,89.99,76.99])
        self.assertEqual(items[0]['quantity'], 2)
        self.assertEqual(items[1]['total_raw'], 89.90)
        self.assertEqual(items[0]['price'], 103.89)

    def test_payment_mismatch(self):
        for parser, fixture in [(parse_inline_tax_products, INLINE_1), (parse_tax_price_first_products, PRICE_FIRST)]:
            self.assertEqual(parser(rows([s if not s.startswith('БЕЗНАЛИЧНЫМИ') else 'БЕЗНАЛИЧНЫМИ 1.00' for s in fixture])), [])

    def test_missing_fiscal_context(self):
        for parser, fixture in [(parse_inline_tax_products, INLINE_1), (parse_tax_price_first_products, PRICE_FIRST)]:
            self.assertEqual(parser(rows(fixture[:-1])), [])

    def test_explicit_quantity_conflict(self):
        altered = [s.replace('89.99 1 89.99', '89.99 2 89.99') for s in INLINE_2]
        self.assertEqual(parse_inline_tax_products(rows(altered)), [])

    def test_nonintegral_quantity(self):
        altered = [s.replace('79.99 159.98', '79.99 159.97') for s in INLINE_1]
        self.assertEqual(parse_inline_tax_products(rows(altered)), [])

    def test_large_raw_error(self):
        altered = [s.replace('89.90', '80.90') for s in PRICE_FIRST]
        self.assertEqual(parse_tax_price_first_products(rows(altered)), [])

    def test_mixed_payment(self):
        self.assertEqual(parse_inline_tax_products(rows(INLINE_1 + ['НАЛИЧНЫМИ 1.00'])), [])
        self.assertEqual(parse_tax_price_first_products(rows(PRICE_FIRST + ['НАЛИЧНЫМИ 1.00'])), [])
