import unittest
from extract_items import _fix_price_first_name, parse_structured_items
from test_price_first_phone import J2, J3, J4, rows
from test_price_first_products import FIXTURES, rows as archive_rows


class PriceFirstNameTests(unittest.TestCase):
    def test_phone_sushi(self):
        item = parse_structured_items(rows(J2))[0]
        self.assertEqual(item['name'], 'Суши-болы с курицей и соусом Никей')
        self.assertEqual(item['name_raw'], 'Сам- болы с курицей и соусом Никей')
        self.assertEqual((item['quantity'], item['price'], item['total']), (1.0, 138.0, 138.0))

    def test_archive_sushi(self):
        item = parse_structured_items(archive_rows(FIXTURES['018_Jiznmart_2']))[0]
        self.assertEqual(item['name'], 'Суши-болы с курицей и соусом Никей')
        self.assertEqual(item['name_raw'], 'Сши болы с курицей и соусом Никей')

    def test_water_and_raw_total(self):
        item = parse_structured_items(rows(J4))[1]
        self.assertEqual(item['name'], 'Вода минеральная газированная 0.3 литра')
        self.assertEqual(item['name_raw'], 'Вола минеральная газированная 0.3 литра')
        self.assertEqual((item['quantity'], item['price'], item['total'], item['total_raw']), (1., 34., 34., 24.))
        self.assertEqual(parse_structured_items(rows(J3))[0]['name'], 'Вода минеральная негазированная 0.3')

    def test_cappuccino(self):
        item = parse_structured_items(archive_rows(FIXTURES['017_Jiznmart_1']))[0]
        self.assertEqual(item['name'], 'Капучино Миндальное. Миндаль')
        self.assertEqual(item['name_raw'], 'Капучино Миндальное. Миндаль>')
        self.assertEqual(item['total'], 297.)

    def test_context_guard(self):
        for name in ['Вола', 'Сам- болы с рыбой', 'Марка A>', 'Суши-болы с курицей и соусом Никей']:
            with self.subTest(name=name):
                self.assertEqual(_fix_price_first_name(name), name)
