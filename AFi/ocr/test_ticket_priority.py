# ============================================================
# Регрессионный тест приоритета многострочных билетов AFi
# ============================================================
import unittest
from extract_items import detect_receipt_type, parse_structured_items


class TicketPriorityTests(unittest.TestCase):
    def test_phone_bilet_3(self):
        # Существенные строки из лога телефона; служебные реквизиты опущены.
        lines = [
            ['6CO'], ['КАССИР: Менеджер смены'],
            ['1.Билет'], ['1 X 600.00', '=600.00 PYB'],
            ['2.Билет'], ['1 X 600.00', '600.00 PYB'],
            ['3.Билет'], ['1 X 600.00', '600.00 PY6'],
            ['1800.00 PYБ'], ['ИТОГ'],
            ['ПРЕДВАРИТЕЛЬНАЯ ОПЛАТА (АВАНС)', '=1800.00 PYB'],
            ['СУММА БЕЗ НДС', '1800.00 PYB'],
        ]
        for variant in (lines, [line for line in lines if line != ['ИТОГ']]):
            with self.subTest(with_total=['ИТОГ'] in variant):
                rows = [[{'text': text} for text in row] for row in variant]
                self.assertEqual(detect_receipt_type(rows), 'tickets')
                self.assertEqual(parse_structured_items(rows), [dict(
                    name='Билет', name_raw='Билет', quantity=3.0,
                    price=600.0, total=1800.0)])

    def test_product_headers_keep_priority(self):
        rows = [[{'text': text}] for text in (
            'НАИМЕНОВАНИЕ', 'Билет', '1 X 600.00 600.00 RUB', 'ИТОГ')]
        self.assertEqual(detect_receipt_type(rows), 'products')


if __name__ == '__main__':
    unittest.main()
