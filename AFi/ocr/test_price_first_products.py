import unittest
from extract_items import parse_price_first_products

FIXTURES = {'017_Jiznmart_1': [['ОНЛАЙН-КАССА'], ['ATO'], ['Кассовый чек'], ['Заказ', 'A18'], ['Капучино Миндальное. Миндаль>', '297.00*1WT.', '=297.00'], ['Ндс не облагается'], ['ИТОГ', '-297.00'], ['БЕЗНАЛИЧНЫМИ', '=297.00'], ['ПРИХОД']], '018_Jiznmart_2': [['ОНЛАЙН-КАССА'], ['ATO'], ['Кассовый чек'], ['Зака3 A21'], ['Сши болы с курицей и соусом Никей', '138.00*1MT.', '=138.00'], ['нас не облагается'], ['Куриная котлета с рисом и овощами', '170.00*1WT.', '=170.00'], ['ндс не облагается'], ['ИТОГ', '308.00'], ['БЕЗНАЛИЧНЫМИ', '=308.00'], ['ПРИХОД']], '019_Jiznmart_3': [['ОНЛАЙН-КАССА'], ['ATOK'], ['Кассовый'], ['эаказ', '920'], ['Вода минеральная негазированная 0.3', '34.00*1WT.', '=34.00'], ['ндс не облагается [M+] 4268'], ['ИТОГ', '-34.00'], ['БЕЗНАЛИЧНЫМИ', '=34.00'], ['ПРИХОД']], '020_Jiznmart_4': [['ОНЛАЙН-КАССА'], ['ATO'], ['Кассовый чек'], ['Заказ B19'], ['Капучино', '212.00*1WT.', '=212 00'], ['НДС не облагается'], ['Вола минеральная газированная 0.3 литра', '34.00*1WT.', '-24.00'], ['ндС не облагается (M+] 2770'], ['ИТОГ', '246.00'], ['БЕЗНАЛИЧНЫМИ', '=246.00'], ['ПРИХОД']]}

def rows(lines):
    return [[{"text": t} for t in line] for line in lines]

class PriceFirstTests(unittest.TestCase):
    def test_real_receipts(self):
        for (key, lines), amounts in zip(FIXTURES.items(), [[297], [138,170], [34], [212,34]]):
            with self.subTest(key=key):
                self.assertEqual([i["total"] for i in parse_price_first_products(rows(lines))], amounts)

    def test_bad_payment(self):
        lines = [list(l) for l in next(iter(FIXTURES.values()))]
        next(l for l in lines if l[0]=="БЕЗНАЛИЧНЫМИ")[1] = "=1.00"
        self.assertEqual(parse_price_first_products(rows(lines)), [])

    def test_no_tax(self):
        lines = [l for l in next(iter(FIXTURES.values())) if "облагается" not in l[0].lower()]
        self.assertEqual(parse_price_first_products(rows(lines)), [])

    def test_corrected_raw_total(self):
        items = parse_price_first_products(rows(list(FIXTURES.values())[-1]))
        self.assertEqual(items[1]["total_raw"], 24.0)

    def test_no_fiscal_context(self):
        lines = [l for l in next(iter(FIXTURES.values())) if l[0] != "ПРИХОД"]
        self.assertEqual(parse_price_first_products(rows(lines)), [])
