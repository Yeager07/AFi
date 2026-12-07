"""Регрессии подтверждённых операций; реквизиты обезличены."""
import unittest
from extract_items import (parse_transport_ticket, parse_terminal_payment,
                           parse_bank_transfer, parse_structured_items)

TICKET = ['БИЛЕТ НА АВТОБУС','ПОЛНЫЙ БИЛЕТ','СТОИМОСТЬ ПО ТАРИФУ 735',
          'КАССОВЫЙ ЧЕК/ПРИХОД','БHЛЕТ 123456 ПАССАЖИРСКИИ','1X 735.00',
          '735.00','НТОГ','735.00','ПОЛУЧЕНО: 735.00']
TERMINAL = ['ТЕPМИНAЛ: TEST','ОПЛАТА','ОДОБРЕНО','500.00 RUB','CYMMA:',
            'КОМИССИЯ БАНКА-ЭКВАЙЕРА: Q.00 RUB']
TRANSFER = ['Чек по операции','Перевод по СБП','Сумма перевода','500.00 P',
            'Комиссия','0.00 P','Номер операции в Сбп','TEST']


def rows(lines):
    return [[{'text': x, 'confidence': .99}] for x in lines]


class OperationTests(unittest.TestCase):
    def test_ticket(self):
        self.assertEqual(parse_structured_items(rows(TICKET))[0],
                         dict(name='Билет на автобус', name_raw='БИЛЕТ НА АВТОБУС', quantity=1., price=735., total=735.))

    def test_terminal(self):
        self.assertEqual(parse_structured_items(rows(TERMINAL))[0]['name'], 'Оплата через терминал')
        self.assertEqual(parse_structured_items(rows(TERMINAL))[0]['total'], 500.)

    def test_transfer(self):
        self.assertEqual(parse_structured_items(rows(TRANSFER))[0]['name'], 'Перевод по СБП')
        self.assertEqual(parse_structured_items(rows(TRANSFER))[0]['total'], 500.)

    def test_ticket_bad_payment(self):
        self.assertEqual(parse_transport_ticket(rows(TICKET[:-1]+['ПОЛУЧЕНО: 730.00'])), [])

    def test_ticket_bad_quantity(self):
        self.assertEqual(parse_transport_ticket(rows([x.replace('1X','2X') for x in TICKET])), [])

    def test_ticket_bad_tariff(self):
        self.assertEqual(parse_transport_ticket(rows([x.replace('ТАРИФУ 735','ТАРИФУ 730') for x in TICKET])), [])

    def test_terminal_declined(self):
        self.assertEqual(parse_terminal_payment(rows([x.replace('ОДОБРЕНО','НЕ ОДОБРЕНО') for x in TERMINAL])), [])

    def test_terminal_missing_amount(self):
        self.assertEqual(parse_terminal_payment(rows([x for x in TERMINAL if x!='500.00 RUB'])), [])

    def test_terminal_ambiguous_amount(self):
        self.assertEqual(parse_terminal_payment(rows(TERMINAL[:5]+['510.00 RUB']+TERMINAL[5:])), [])

    def test_transfer_cancelled(self):
        self.assertEqual(parse_bank_transfer(rows(TRANSFER+['ОТМЕНА ОПЕРАЦИИ'])), [])

    def test_transfer_missing_amount(self):
        self.assertEqual(parse_bank_transfer(rows([x for x in TRANSFER if x!='500.00 P'])), [])

    def test_transfer_duplicate_label(self):
        self.assertEqual(parse_bank_transfer(rows(TRANSFER+['Сумма перевода','500.00 P'])), [])

    def test_wrong_document_type(self):
        retail = rows(['КАССОВЫЙ ЧЕК','НАИМЕНОВАНИЕ КОЛ-ВО ЦЕНА СТОИМОСТЬ','ИТОГ 500.00'])
        for parser in (parse_transport_ticket, parse_terminal_payment, parse_bank_transfer):
            self.assertEqual(parser(retail), [])
