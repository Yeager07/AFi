"""Контекстные признаки типов документов и защита резервного результата."""
import unittest
from extract_items import detect_receipt_type, parse_structured_items


def rows(*lines):
    return [[{'text': line}] for line in lines]


class ClassifierGuardTests(unittest.TestCase):
    def test_frozen_burger(self):
        self.assertEqual(detect_receipt_type(rows('КАССОВЫЙ ЧЕК', 'БУРГЕР ЗАМОРОЖЕННЫЙ', 'ИТОГ 149.00')), 'products')

    def test_dishwasher_tablets(self):
        self.assertEqual(detect_receipt_type(rows('КАССОВЫЙ ЧЕК', 'ТАБЛЕТКИ ДЛЯ ПОСУДОМОЕЧНОЙ МАШИНЫ', 'ИТОГ 299.00')), 'products')

    def test_sbp_retail(self):
        self.assertEqual(detect_receipt_type(rows('КАССОВЫЙ ЧЕК', 'ОПЛАТА ЧЕРЕЗ СБП', 'ИТОГ 100.00')), 'products')

    def test_operation_number_only(self):
        self.assertEqual(detect_receipt_type(rows('НОМЕР ОПЕРАЦИИ 123')), 'unknown')

    def test_gift_ticket_only(self):
        self.assertEqual(detect_receipt_type(rows('ПОДАРОЧНЫЙ БИЛЕТ НА АВТОБУС')), 'unknown')

    def test_sbp_only(self):
        self.assertEqual(detect_receipt_type(rows('СБП')), 'unknown')

    def test_brand_after_table_header(self):
        self.assertEqual(detect_receipt_type(rows('КАССОВЫЙ ЧЕК', 'НАИМЕНОВАНИЕ', 'БУРГЕР КИНГ', 'ИТОГ 100.00')), 'products')

    def test_pharmacy_word_after_table_header(self):
        self.assertEqual(detect_receipt_type(rows('КАССОВЫЙ ЧЕК', 'НАИМЕНОВАНИЕ', 'АПТЕКА ДОМАШНЯЯ', 'ИТОГ 100.00')), 'products')

    def test_pharmacy_header(self):
        self.assertEqual(detect_receipt_type(rows('АПТЕКА ВИТА', 'КАССОВЫЙ ЧЕК', 'НАИМЕНОВАНИЕ', 'ИТОГ 100.00')), 'pharmacy')

    def test_restaurant_header(self):
        self.assertEqual(detect_receipt_type(rows('БУРГЕР РУС', 'КАССОВЫЙ ЧЕК', 'ИТОГ 100.00')), 'fastfood')

    def test_incomplete_form(self):
        data = rows('БЛАНК-ЗАКАЗ', 'НЕ ОПЛАЧЕН', 'ИТОГ 100.00')
        self.assertEqual(detect_receipt_type(data), 'form')
        self.assertEqual(parse_structured_items(data), [])

    def test_incomplete_terminal(self):
        data = rows('ТЕРМИНАЛ: TEST', 'ОПЛАТА', 'ИТОГ 100.00')
        self.assertEqual(detect_receipt_type(data), 'terminal')
        self.assertEqual(parse_structured_items(data), [])

    def test_transfer_without_amount(self):
        data = rows('ЧЕК ПО ОПЕРАЦИИ', 'ПЕРЕВОД ПО СБП', 'ИТОГ 100.00')
        self.assertEqual(detect_receipt_type(data), 'transfer')
        self.assertEqual(parse_structured_items(data), [])

    def test_incomplete_ticket(self):
        data = rows('БИЛЕТ НА АВТОБУС', 'КАССОВЫЙ ЧЕК', 'ИТОГ 100.00')
        self.assertEqual(detect_receipt_type(data), 'tickets')
        self.assertEqual(parse_structured_items(data), [])

    def test_auxiliary_total(self):
        self.assertEqual(detect_receipt_type(rows('ИТОГ КОМИССИИ 100.00')), 'unknown')


if __name__ == '__main__':
    unittest.main()
