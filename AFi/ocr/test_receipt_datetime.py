"""Receipt calendar date regression tests (no personal receipt data)."""
import unittest
from datetime import date
from extract_items import extract_receipt_datetime

TODAY = date(2026, 12, 12)


def rows(*lines):
    return [[{'text': line}] for line in lines]


def retail(*lines):
    return rows('КАССОВЫЙ ЧЕК', 'ПРИХОД', 'МОЛОКО 100.00', 'ИТОГ 100.00', *lines)


class ReceiptDatetimeTests(unittest.TestCase):
    def get(self, data):
        return extract_receipt_datetime(data, today=TODAY)

    def test_numeric_formats(self):
        for value in ('07.12.2026', '07.12.26', '07/12/2026', '07-12-2026', '2026-12-07', '07 .12.26'):
            with self.subTest(value=value):
                self.assertEqual(self.get(retail('Дата: '+value+' 18:45')), '2026-12-07T18:45')

    def test_seconds(self):
        self.assertEqual(self.get(retail('Дата: 07.12.26 18:45:32')), '2026-12-07T18:45:32')

    def test_iso_timestamp(self):
        self.assertEqual(self.get(retail('Дата: 2026-12-07T18:45:32')), '2026-12-07T18:45:32')

    def test_date_only(self):
        self.assertEqual(self.get(retail('Дата покупки: 07.12.2026')), '2026-12-07')

    def test_split_time(self):
        self.assertEqual(self.get(retail('Дата: 07.12.2026','Время: 18:45')), '2026-12-07T18:45')

    def test_split_label(self):
        self.assertEqual(self.get(retail('Дата:', '07.12.2026 18:45')), '2026-12-07T18:45')

    def test_fiscal_header(self):
        self.assertEqual(self.get(rows('КАССОВЫЙ ЧЕК','РН ККТ: 12345 07.12.26 18:45','ИТОГ 100.00')), '2026-12-07T18:45')

    def test_fiscal_footer(self):
        self.assertEqual(self.get(retail('РН ККТ 12345','07.12.26 18:45')), '2026-12-07T18:45')

    def test_missing_time_separator(self):
        self.assertEqual(self.get(retail('РН ККТ 12345','07.12.26 18 45')), '2026-12-07')

    def test_invalid_calendar(self):
        for value in ('31.02.2026','29.02.2026','00.12.26','08.13.26','21.081.2025','15.11.261'):
            with self.subTest(value=value):
                self.assertIsNone(self.get(retail('Дата: '+value+' 18:45')))

    def test_leap_year(self):
        self.assertEqual(self.get(retail('Дата: 29.02.2024 12:00')), '2024-02-29T12:00')

    def test_future_date(self):
        self.assertIsNone(self.get(retail('Дата: 13.12.2026 00:01')))

    def test_invalid_time(self):
        self.assertEqual(self.get(retail('Дата: 07.12.2026 25:61')), '2026-12-07')

    def test_conflicting_dates(self):
        self.assertIsNone(self.get(retail('Дата: 07.12.26 18:45','РН ККТ 12345 08.12.26 18:45')))

    def test_conflicting_times(self):
        self.assertEqual(self.get(retail('Дата: 07.12.26 18:45','РН ККТ 12345 07.12.26 18:46')), '2026-12-07')

    def test_duplicate_timestamp(self):
        self.assertEqual(self.get(retail('Дата: 07.12.26 18:45','РН ККТ 12345 07.12.26 18:45')), '2026-12-07T18:45')

    def test_expiry_and_manufacture(self):
        self.assertEqual(self.get(retail('Годен до 09.12.26 12:00','Дата изготовления: 06.12.26','Дата покупки: 07.12.26 18:45')), '2026-12-07T18:45')

    def test_split_expiry(self):
        self.assertIsNone(self.get(retail('РН ККТ 12345','Годен до','07.12.26 18:45')))

    def test_ui_date(self):
        self.assertEqual(self.get(rows('AFi','Фото чека','08.12.2026','КАССОВЫЙ ЧЕК','ИТОГ 100.00','Дата: 07.12.26 18:45')), '2026-12-07T18:45')

    def test_bus_schedule(self):
        data = rows('БИЛЕТ НА АВТОБУС','ОТПРАВЛЕНИЕ','08.12.26 12:20','ПРИБЫТИЕ 08.12.26 15:20','РН ККТ: 12345 07.12.26 18:45','КАССОВЫЙ ЧЕК/ПРИХОД','ИТОГ 735.00')
        self.assertEqual(self.get(data), '2026-12-07T18:45')

    def test_order_creation_not_payment(self):
        self.assertIsNone(self.get(rows('БЛАНК-ЗАКАЗ от 07.12.2026','Состояние Оплачен','ИТОГ 100.00')))

    def test_explicit_order_payment_date(self):
        self.assertEqual(self.get(rows('БЛАНК-ЗАКАЗ от 06.12.2026','Состояние Оплачен','Дата оплаты: 07.12.2026','ИТОГ 100.00')), '2026-12-07')

    def test_transfer_written_month(self):
        self.assertEqual(self.get(rows('СБЕР БАНК','Чек по операции','15 октября 2026 08:20:47 (МСК)','Перевод по СБП','Сумма перевода','500.00')), '2026-10-15T08:20:47')

    def test_no_date(self):
        for data in ([], None, retail('ЧЕК: 101.98.133'), retail('18:45'), rows('07.12.2026 18:45')):
            with self.subTest(data=data):
                self.assertIsNone(self.get(data))

    def test_no_input_mutation(self):
        data = retail('Дата: 07.12.26 18:45')
        import copy
        original = copy.deepcopy(data)
        self.get(data)
        self.assertEqual(data, original)


if __name__ == '__main__':
    unittest.main()
