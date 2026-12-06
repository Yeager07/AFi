import unittest
from extract_items import parse_multiline_purchase, parse_advance_payment, parse_structured_items

# Обезличенные строки архивных чеков; фискальные номера заменены.
FISCAL = ['РН ККТ: 0000000000000000', '3H KKT: 0000000000000000', 'ПРИХОД']
MONEY = ['КAССОВЫЙ ЧЕК', 'Продажа №13736 Смена №117', 'Входной билет',
         '1.000 T.X 100.00 =100.00', 'ИТОГ 100', 'CyMMa BE3 HAC ≡100.00', 'НАЛИЧНЫМИ =100.00'] + FISCAL
MEAT = ['КAСCOВЫЙ ЧЕK', 'Продажа №112993 смена №588', 'МЯСНЫЕ ПОЛУФАБРИКАТЫ',
        '1.000 ШТ. X 612.00 ≡612.00', 'HAC 5% ≡29.14', 'ИТОГ =612.00',
        'CyMMa HAC 5% ≡29.14', 'БЕЗНАЛИЧНbМИ ≡612.00'] + FISCAL
SPORT = ['Кассовый', 'Pасчетов Первомайский', '24500.00 *1 =24500.00', 'HAC He облагается',
         'ABAHC', 'ИТОГ =24500.00', 'CYMMA BE3 HAC =24500.00', 'БЕ3НАЛИЧНЫМИ =24500.00'] + FISCAL


def rows(lines):
    return [[{'text': s}] for s in lines]


class MultilinePurchaseTests(unittest.TestCase):
    def test_money(self):
        item, = parse_multiline_purchase(rows(MONEY))
        self.assertEqual((item['name'], item['quantity'], item['price'], item['total']), ('Входной билет', 1, 100, 100))

    def test_meat(self):
        item, = parse_multiline_purchase(rows(MEAT))
        self.assertEqual((item['name'], item['quantity'], item['price'], item['total']), ('МЯСНЫЕ ПОЛУФАБРИКАТЫ', 1, 612, 612))

    def test_advance(self):
        item, = parse_advance_payment(rows(SPORT))
        self.assertEqual((item['name'], item['name_raw'], item['quantity'], item['price'], item['total']), ('Аванс', 'ABAHC', 1, 24500, 24500))

    def test_no_fiscal(self):
        for parser, fixture in [(parse_multiline_purchase, MONEY), (parse_advance_payment, SPORT)]:
            self.assertEqual(parser(rows(fixture[:-3])), [])

    def test_wrong_payment(self):
        self.assertEqual(parse_multiline_purchase(rows([s.replace('НАЛИЧНЫМИ =100.00', 'НАЛИЧНЫМИ =99.00') for s in MONEY])), [])

    def test_mixed_payment(self):
        self.assertEqual(parse_multiline_purchase(rows(MONEY + ['БЕЗНАЛИЧНЫМИ 1.00'])), [])

    def test_wrong_arithmetic(self):
        self.assertEqual(parse_multiline_purchase(rows([s.replace('1.000 T.X', '2.000 T.X') for s in MONEY])), [])

    def test_service_name(self):
        self.assertEqual(parse_multiline_purchase(rows([s.replace('Входной билет', 'СУММА НДС') for s in MONEY])), [])

    def test_missing_advance(self):
        self.assertEqual(parse_advance_payment(rows([s for s in SPORT if s != 'ABAHC'])), [])

    def test_extra_product(self):
        self.assertEqual(parse_multiline_purchase(rows(MONEY[:4] + ['Другой товар', '1.000 ШТ. X 10.00 =10.00'] + MONEY[4:])), [])

    def test_wrong_advance_amount(self):
        self.assertEqual(parse_advance_payment(rows([s.replace('24500.00 *1', '24501.00 *1') for s in SPORT])), [])
