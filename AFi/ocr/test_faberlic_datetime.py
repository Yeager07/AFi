"""Paid order date regressions using existing anonymized fixtures."""
import copy
import unittest
from datetime import date
from extract_items import group_into_rows, extract_receipt_datetime
from test_order_form import FORM1, FORM2
from test_order_form_phone import PHONE1, PHONE2


class FaberlicDatetimeTests(unittest.TestCase):
    def get(self, rows):
        return extract_receipt_datetime(rows, today=date(2026, 12, 12))

    def form(self, fixture=FORM1):
        return group_into_rows(copy.deepcopy(fixture))

    def test_paid_forms(self):
        for fixture in (FORM1, FORM2, PHONE1, PHONE2):
            with self.subTest(fixture=fixture[0]['text']):
                self.assertEqual(self.get(self.form(fixture)), '2026-01-01')

    def test_unpaid(self):
        blocks = copy.deepcopy(FORM1)
        next(b for b in blocks if b['text'] == 'Оплачен')['text'] = 'Не оплачен'
        self.assertIsNone(self.get(group_into_rows(blocks)))

    def test_unpaid_explicit_date(self):
        self.assertIsNone(self.get([[{'text': t}] for t in ('БЛАНК-ЗАКАЗ от 01.01.2026', 'Не оплачен', 'Дата оплаты: 02.01.2026')]))

    def test_explicit_payment_priority(self):
        self.assertEqual(self.get(self.form() + [[{'text': 'Дата оплаты: 02.01.2026 12:30'}]]), '2026-01-02T12:30')

    def test_invalid_payment_does_not_fallback(self):
        self.assertIsNone(self.get(self.form() + [[{'text': 'Дата оплаты: 31.02.2026'}]]))

    def test_conflicting_payment_dates(self):
        self.assertIsNone(self.get(self.form() + [[{'text': 'Дата оплаты: 02.01.2026'}], [{'text': 'Дата оплаты: 03.01.2026'}]]))

    def test_bad_order_dates(self):
        for value in ('31.02.2026', '13.12.2026', '21.081.2025'):
            with self.subTest(value=value):
                blocks = copy.deepcopy(FORM1)
                blocks[0]['text'] = blocks[0]['text'].replace('01.01.2026', value)
                self.assertIsNone(self.get(group_into_rows(blocks)))

    def test_unconfirmed_form(self):
        self.assertIsNone(self.get([[{'text': t}] for t in ('БЛАНК-ЗАКАЗ 1234-123456789-1 от 01.01.2026', 'Оплачен', 'ИТОГ 100.00')]))

    def test_no_mutation(self):
        rows = self.form()
        original = copy.deepcopy(rows)
        self.get(rows)
        self.assertEqual(rows, original)
