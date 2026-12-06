import unittest
from extract_items import parse_price_first_products, parse_structured_items, normalize_header

# Строки из логов телефона; персональные и фискальные номера заменены.
FOOTER = ['3H KKT 00000000000000', 'PH KKT 0000000000000000', 'MHH 000000000000']
J2 = ['ОНЛАЙН-КАССА','ATO','Кассовый чек','Заказ A21', 'Сам- болы с курицей и соусом Никей 138.00*1WT. =138.00','нас не облагается','Куриная котлета с рисом и овощами 170.00*1Wr. =170.00','ндс не облагается','ИТОГ 308.00','ПАО СБЕРБАНК','Сумна <Руб»: 308.00','ОДОБРЕНО','СYМMA 6ЕЗ НДС =308.00','БЕЗНАЛИЧНЫМИ -308.00', *FOOTER,'ПРИХОД']
J3 = ['ОНЛАЙН-КАССА','ATOK','Кассовый','эаказ 920','Вода минеральная негазированная 0.3 34.00*1WT. =34.00','ндС не облагается [M+] 4268','ИТОГ -34.00','-34.00','БЕЗНАЛИЧНЫМИ =34.00',*FOOTER,'ГРИХОД']
J4 = ['ОНЛАЙН-КАССА','ATOI','Кассовый чек','заказ B19','Капучино 212.00*1WT. =212 00','ндС не облагается','Вола минеральная газированная 0.3 литра 34.00*1WT. -24.00','ндС не облагается [M+] 2770','ИТОГ 246.00','ПАО СБЕРБАНК','Сумма <Руб»: 246.00','Комиссия за олерацию - 0 Руб.','ОДОБРЕНО','CYMMA 6E3 HДС =246.00','=246.00',*FOOTER,'ПРИХОД']

def rows(lines):
    return [[{'text': line}] for line in lines]

class PriceFirstPhoneTests(unittest.TestCase):
    def test_phone_j2(self):
        self.assertEqual([x['total'] for x in parse_structured_items(rows(J2))], [138,170])
    def test_phone_j3(self):
        self.assertEqual([x['total'] for x in parse_structured_items(rows(J3))], [34])
        self.assertNotEqual(parse_structured_items(rows(J3))[0]['name'], 'Чек')
    def test_phone_j4(self):
        items = parse_structured_items(rows(J4))
        self.assertEqual([x['total'] for x in items], [212,34])
        self.assertEqual(items[1]['total_raw'],24)
    def test_missing_approval(self):
        self.assertEqual(parse_price_first_products(rows([s for s in J4 if s != 'ОДОБРЕНО'])), [])
    def test_bank_amount_mismatch(self):
        self.assertEqual(parse_price_first_products(rows([s.replace('Сумма <Руб»: 246.00','Сумма <Руб»: 245.00') for s in J4])), [])
    def test_missing_fiscal_context(self):
        self.assertEqual(parse_price_first_products(rows([s for s in J3 if s not in FOOTER])), [])
    def test_explicit_mismatch(self):
        self.assertEqual(parse_price_first_products(rows(J4+['БЕЗНАЛИЧНЫМИ =245.00'])), [])
    def test_missing_unlabeled_amount(self):
        self.assertEqual(parse_price_first_products(rows([s for s in J4 if s != '=246.00'])), [])
