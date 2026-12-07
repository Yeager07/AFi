"""Проверки денежных значений конечного результата AFi v3.12.7.2."""
import unittest
from extract_items import find_total, parse_structured_items, make_fallback_item
from test_price_first_phone import J3, J2


def rows(lines):
    return [[{'text': line}] for line in lines]


def receipt(*lines):
    return rows(['КАССОВЫЙ ЧЕК', 'ПРИХОД', 'НАИМЕНОВАНИЕ', *lines])


class FinancialGuardTests(unittest.TestCase):
    def reject(self, *lines):
        self.assertEqual(parse_structured_items(receipt(*lines)), [])

    def test_negative_quantity(self):
        self.reject('МОЛОКО -1ШТ. X 100.00 100.00', 'ИТОГ 100.00')

    def test_zero_quantity(self):
        self.reject('МОЛОКО 0ШТ. X 100.00 0.00', 'ИТОГ 100.00')

    def test_negative_price(self):
        self.reject('МОЛОКО 1ШТ. X −100.00 100.00', 'ИТОГ 100.00')

    def test_negative_row_total(self):
        self.reject('МОЛОКО 1ШТ. X 100.00 -100.00', 'ИТОГ 100.00')

    def test_negative_price_without_quantity(self):
        self.reject('МОЛОКО -100.00', 'ИТОГ 100.00')

    def test_negative_receipt_total(self):
        for line in ('ИТОГ -100.00', 'ИТОГО К ОПЛАТЕ −100.00'):
            with self.subTest(line=line):
                self.assertIsNone(find_total(receipt(line))[0])
                self.reject(line)

    def test_split_negative_total(self):
        self.reject('ИТОГ', '-100.00')

    def test_conflicting_explicit_totals(self):
        self.reject('ИТОГ 100.00', 'ИТОГО 200.00')

    def test_conflicting_split_totals(self):
        self.reject('ИТОГ', '100.00', 'ИТОГО 200.00')

    def test_ambiguous_total_row(self):
        self.reject('ИТОГ 100.00 200.00')

    def test_auxiliary_totals(self):
        for text in ('ИТОГ КОМИССИИ', 'ИТОГО СКИДОК', 'ИТОГО БОНУСОВ', 'ИТОГО БАЛЛОВ', 'ИТОГ НДС', 'ИТОГ СДАЧА'):
            with self.subTest(text=text):
                data = receipt(text + ' 10.00')
                self.assertIsNone(find_total(data)[0])
                self.assertEqual(parse_structured_items(data), [])

    def test_auxiliary_after_actual_total(self):
        data = receipt('ИТОГ 100.00', 'ИТОГО СКИДОК 200.00')
        self.assertEqual(find_total(data)[0], 100)
        self.assertEqual(parse_structured_items(data)[0]['total'], 100)

    def test_conflicting_cashless_fallback(self):
        self.reject('ИТОГ 100.00', 'БЕЗНАЛИЧНЫМИ 200.00')

    def test_conflicting_split_payment(self):
        self.reject('ИТОГ 100.00', 'БЕЗНАЛИЧНЫМИ', '200.00')

    def test_conflicting_cashless_structured(self):
        self.reject('МОЛОКО 1ШТ. X 100.00 100.00', 'ИТОГ 100.00', 'БЕЗНАЛИЧНЫМИ 200.00')

    def test_duplicate_payment(self):
        self.reject('ИТОГ 100.00', 'БЕЗНАЛИЧНЫМИ 100.00', 'БЕЗНАЛИЧНЫМИ 100.00')

    def test_negative_payment(self):
        self.reject('ИТОГ 100.00', 'БЕЗНАЛИЧНЫМИ -100.00')

    def test_mixed_payment(self):
        data = receipt('ИТОГ 100.00', 'НАЛИЧНЫМИ 30.00', 'БЕЗНАЛИЧНЫМИ 70.00')
        self.assertEqual(parse_structured_items(data)[0]['total'], 100)
        self.reject('ИТОГ 100.00', 'НАЛИЧНЫМИ 30.00', 'БЕЗНАЛИЧНЫМИ 80.00')

    def test_change_is_not_payment(self):
        data = receipt('ИТОГ 100.00', 'НАЛИЧНЫМИ 100.00', 'ПОЛУЧЕНО 500.00', 'СДАЧА 400.00')
        self.assertEqual(parse_structured_items(data)[0]['total'], 100)

    def test_zero_total(self):
        self.assertEqual(find_total(receipt('ИТОГ 0.00'))[0], 0)
        self.reject('МОЛОКО 1ШТ. X 100.00 100.00', 'ИТОГ 0.00')

    def test_gift(self):
        items = parse_structured_items(receipt('ПОДАРОК 1ШТ. X 0.00 0.00', 'ИТОГ 0.00'))
        self.assertEqual([(i['quantity'], i['price'], i['total']) for i in items], [(1, 0, 0)])

    def test_fractional_price(self):
        items = parse_structured_items(receipt('ПАРФЮМ 1ШТ. X 0.25 0.25', 'ИТОГ 0.25'))
        self.assertEqual([(i['quantity'], i['price'], i['total']) for i in items], [(1, .25, .25)])

    def test_weight(self):
        items = parse_structured_items(receipt('ЯБЛОКИ 0.321КГ X 749.00 240.43', 'ИТОГ 240.43'))
        self.assertEqual([(i['quantity'], i['price'], i['total']) for i in items], [(.321, 749, 240.43)])

    def test_comma_and_short_integer_totals(self):
        for text, value in [('ИТОГ 100,25', 100.25), ('ИТОГ 35', 35)]:
            with self.subTest(text=text):
                self.assertEqual(find_total(receipt(text))[0], value)
                self.assertEqual(parse_structured_items(receipt(text))[0]['total'], value)

    def test_verified_dash_total(self):
        self.assertEqual(parse_structured_items(rows(J3))[0]['total'], 34)
        broken = [x.replace('=34.00', '=35.00') if x.startswith('БЕЗНАЛИЧНЫМИ') else x for x in J3]
        self.assertEqual(parse_structured_items(rows(broken)), [])

    def test_verified_dash_payment(self):
        self.assertEqual(sum(i['total'] for i in parse_structured_items(rows(J2))), 308)

    def test_price_first_negative_quantity(self):
        self.reject('Капучино 100.00*-1WT. =100.00', 'ИТОГ 100.00')

    def test_price_first_negative_price(self):
        self.reject('Капучино -100.00*1WT. =100.00', 'ИТОГ 100.00')

    def test_nonfinite_fallback(self):
        for amount in (float('nan'), float('inf'), float('-inf'), 0, -10):
            self.assertEqual(make_fallback_item(amount), [])


if __name__ == '__main__':
    unittest.main()
