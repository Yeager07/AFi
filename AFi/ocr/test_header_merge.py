import copy
import unittest
from extract_items import (_split_header_product_row, split_merged_product_rows,
                           detect_receipt_type, parse_structured_items, find_total)


def row(values):
    return [{'text': t, 'x_min': x, 'y_center': y} for t, x, y in values]


def header_product(name='РИС КРУГЛОЗЕРНЫИ УВЕЛКА К/ НАС103',
                   price='89.99', title='НАИМЕНОВАНИЕ', combined=False):
    # Синтетическая геометрия: телефонный лог содержит текст, но не bbox.
    values = [(name, 350, 806), (title, 351, 791), ('HAC', 522, 792),
              ('КОЛ-ВО', 572, 791), ('ЦЕHA', 643, 792), ('СТОИМОСТЬ', 693, 792)]
    if combined:
        values += [('1.000UT. X ' + price, 573, 807), (price, 719, 807)]
    else:
        values += [('1.000ШТ. X', 573, 807), (price, 655, 807), (price, 719, 807)]
    return row(sorted(values, key=lambda a: a[1]))


class HeaderMergeTests(unittest.TestCase):
    def test_header_and_first_product(self):
        rows = split_merged_product_rows([header_product(), row([('ИТОГ:', 350, 830), ('89.99', 719, 830)])])
        self.assertEqual(len(rows), 3)
        items = parse_structured_items(rows)
        self.assertEqual(len(items), 1)
        self.assertTrue(items[0]['name'].startswith('РИС'))
        self.assertEqual(items[0]['total'], 89.99)

    def test_combined_quantity_price_and_typo(self):
        r = header_product('МИНИ-КЕКСЫ ИБИЛЕЙНОЕ С КУС НДС226', '139.99', 'НАЙМЕНОВАНИЕ', True)
        parts = _split_header_product_row(r)
        self.assertEqual(len(parts), 2)
        self.assertEqual(parse_structured_items(parts)[0]['total'], 139.99)

    def test_ordinary_header(self):
        r = row([('НАИМЕНОВАНИЕ',350,791), ('КОЛ-ВО',572,791), ('ЦЕНА',643,792), ('СТОИМОСТЬ',693,792)])
        self.assertEqual(_split_header_product_row(r), [r])

    def test_inconsistent_price(self):
        r = header_product()
        r[-1]['text'] = '90.99'
        self.assertEqual(_split_header_product_row(r), [r])

    def test_bad_geometry(self):
        r = header_product()
        r[0]['y_center'] = 780
        self.assertEqual(_split_header_product_row(r), [r])

    def test_transfer_in_interface(self):
        rows = [row([('КАССОВЫЙ ЧЕК ПРИХОД',350,760)]), header_product(),
                row([('ИТОГ:',350,830), ('89.99',719,830)]), row([('ПереводАришке',350,900)])]
        self.assertEqual(detect_receipt_type(rows), 'products')
        self.assertEqual(detect_receipt_type([row([('Сумма перевода',350,760)]), row([('500.00',350,780)])]), 'transfer')

    def test_total_with_tax_and_payment(self):
        rows = [row([('ИТОГ:',350,830), ('ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10',350,840), ('1969.76',719,830), ('.147.25',719,840)]),
                row([('ОПЛАТА: БЕЗНАЛИЧНЫМИ..',350,870), ('..1969.76',719,870)])]
        self.assertEqual(find_total(rows)[0], 1969.76)
        self.assertIsNone(find_total(rows[:1])[0])

    def test_tax_not_confused_with_payment(self):
        rows = [row([('ИТОГ:',350,830), ('ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10',350,840), ('1969.76',719,830), ('.147.25',719,840)]),
                row([('ОПЛАТА: БЕЗНАЛИЧНЫМИ..',350,870), ('СУММА НДС',350,875), ('..147.25',719,870)])]
        self.assertIsNone(find_total(rows)[0])

if __name__ == '__main__':
    unittest.main()
