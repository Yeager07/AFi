# ============================================================
# test_product_headers.py — неполная шапка товарной таблицы v3.9.1
# OCR-строки Monetka_5 с телефона, без служебных реквизитов.
# ============================================================
import unittest
from decimal import Decimal
from extract_items import (_is_product_zone_header, detect_receipt_type,
                           parse_structured_items, find_total)


def rows(lines):
    return [[{'text': text} for text in row] for row in lines]


MONETKA_5_PHONE = [
    ['000 "ДМОНИС - 2"'],
    ['ЖАССОВИИ ЧЕК ПРИХОД'],
    ['4EK: 102.110.65'],
    ['HAC', 'ЦЕНA', 'СТОИМОСТЬ'],
    ['МОГУРТ ПИТЬЕООМ ИРБИТСКИЙ', 'HAC10', '1.000T. X', '94.99', '94.99'],
    ['(+) 0510'],
    ['МИНИ КРУАССАНЫ  КРЕМОМ ВА НАСТОВ', '1.000UT. X', '159.99', '159.99'],
    ['БАТОН МОЛОЧНЫЙ НАРЕЗКА П/П НАС10В', '1.000NT. X', '74.99', '74.99'],
    ['МАКАРОННЕ ИЗДЕНИЯ МАКОЯ В НАС10В', '1.000T. X', '69.99', '69.99'],
    ['ЯЦО КУРИНОЕ СТ/СО УПАК. 1 НДС10В', '1.000UT. X 139.99', '139.99'],
    ['ИТОГ:', '..539.95'],
    ['ВАПИЧАЯ НАЛОГИ: СУММА НДС 10В..', '...49.09'],
    ['ОПЛАТА: БЕЗНАЛИЧНЫМИ...*.', '..539.95'],
]


class ProductHeaderTests(unittest.TestCase):
    def test_phone_receipt(self):
        data = rows(MONETKA_5_PHONE)
        self.assertEqual(detect_receipt_type(data), 'products')
        self.assertEqual(find_total(data)[0], 539.95)
        items = parse_structured_items(data)
        self.assertEqual(len(items), 5)
        self.assertEqual([i['quantity'] for i in items], [1] * 5)
        self.assertEqual([i['price'] for i in items], [94.99, 159.99, 74.99, 69.99, 139.99])
        self.assertEqual(sum(Decimal(str(i['quantity'])) * Decimal(str(i['price'])) for i in items), Decimal('539.95'))
        self.assertNotIn('Чек', [i['name'] for i in items])
        self.assertNotIn(49.09, [i['price'] for i in items])

    def test_partial_headers(self):
        for header in ['HAC ЦЕНA СТОИМОСТЬ', 'ЦЕНА СТОИМОСТЬ', 'ЦЕНА КОЛ-ВО', 'ЦЕНА КОЛИЧЕСТВО']:
            with self.subTest(header=header):
                self.assertTrue(_is_product_zone_header(header))

    def test_existing_headers(self):
        for header in ['НАИМЕНОВАНИЕ', 'ЦЕНА ДО СКИДКИ', 'КОЛИЧ.']:
            self.assertTrue(_is_product_zone_header(header))

    def test_false_headers(self):
        for header in ['ЦЕНА', 'СТОИМОСТЬ', 'ЦЕНА 34.00 СТОИМОСТЬ 34.00',
                       'ЦЕНА И СТОИМОСТЬ ДОСТАВКИ', 'ОПЛАТА: СТОИМОСТЬ ЦЕНА', 'СУММА НДС 49.09']:
            with self.subTest(header=header):
                self.assertFalse(_is_product_zone_header(header))

    def test_type_without_total_marker(self):
        self.assertEqual(detect_receipt_type(rows([['HAC', 'ЦЕНA', 'СТОИМОСТЬ']])), 'products')


if __name__ == '__main__':
    unittest.main()
