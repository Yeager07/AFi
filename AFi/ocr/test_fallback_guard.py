"""Проверки конечного результата, а не только специализированных обработчиков."""
import unittest
from copy import deepcopy
from extract_items import parse_structured_items, group_into_rows
from test_operations import TICKET, TERMINAL, TRANSFER, rows
from test_order_form import FORM1, FORM2
from test_order_form_phone import PHONE1

class FallbackGuardTests(unittest.TestCase):
    def reject(self, lines):
        self.assertEqual(parse_structured_items(rows(lines)), [])

    def test_cancelled_transfer(self):
        self.reject(TRANSFER + ['ОТМЕНА ОПЕРАЦИИ'])

    def test_duplicate_transfer(self):
        self.reject(TRANSFER + ['Сумма перевода','500.00 P'])

    def test_ticket_payment(self):
        self.reject(TICKET[:-1] + ['ПОЛУЧЕНО: 730.00'])

    def test_ticket_quantity(self):
        self.reject([x.replace('1X','2X') for x in TICKET])

    def test_ticket_tariff(self):
        self.reject([x.replace('ТАРИФУ 735','ТАРИФУ 730') for x in TICKET])

    def test_terminal_declined(self):
        self.reject([x.replace('ОДОБРЕНО','НЕ ОДОБРЕНО') for x in TERMINAL])

    def test_terminal_ambiguous(self):
        self.reject(TERMINAL[:5]+['510.00 RUB']+TERMINAL[5:])

    def test_terminal_duplicate_label(self):
        self.reject(TERMINAL+['СУММА: 500.00 RUB'])

    def test_unpaid_form(self):
        b=deepcopy(FORM1)
        next(x for x in b if x['text']=='Оплачен')['text']='Не оплачен'
        self.assertEqual(parse_structured_items(group_into_rows(b)), [])

    def test_form_missing_status(self):
        b=[deepcopy(x) for x in FORM1 if x['text']!='Оплачен']
        self.assertEqual(parse_structured_items(group_into_rows(b)), [])

    def test_form_conflicting_payment(self):
        b=deepcopy(FORM2)
        [x for x in b if x['text']=='989'][-1]['text']='988'
        self.assertEqual(parse_structured_items(group_into_rows(b)), [])

    def test_form_separate_weak_negation(self):
        b=deepcopy(PHONE1)
        status=next(x for x in b if x['text']=='Оплачн')
        b.append(dict(text='НЕ',confidence=.4,bbox=[[x-130,y] for x,y in status['bbox']]))
        self.assertEqual(parse_structured_items(group_into_rows(b)), [])

    def test_fiscal_refund(self):
        self.reject(['КАССОВЫЙ ЧЕК','ВОЗВРАТ ПРИХОДА','ИТОГ 500.00'])

    def test_ordinary_fallback(self):
        self.assertEqual(parse_structured_items(rows(['КАССОВЫЙ ЧЕК','ПРИХОД','ИТОГ 500.00']))[0]['name'],'Чек')

    def test_product_name_not_status(self):
        self.assertEqual(parse_structured_items(rows(['КАССОВЫЙ ЧЕК','ПРИХОД','КНИГА ОТМЕНА','ИТОГ 500.00']))[0]['name'],'Чек')

if __name__ == '__main__':
    unittest.main()
