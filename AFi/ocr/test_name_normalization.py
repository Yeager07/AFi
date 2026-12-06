# ============================================================
# test_name_normalization.py — Контекстные исправления v3.11.2
# ============================================================
import unittest
from extract_items import fix_name, parse_product_row


class NameNormalizationTests(unittest.TestCase):
    def test_contextual_phrases(self):
        for raw, expected in (
            ('ФАРИ КЛАССИЧЕСКИЙ', 'ФАРШ КЛАССИЧЕСКИЙ'),
            ('БАТОН НОЛОЧНЫЙ', 'БАТОН МОЛОЧНЫЙ'),
            ('СИР ТИЛЬЗИТЕР', 'СЫР ТИЛЬЗИТЕР'),
            ('ОСВЕХАМЦИЕ ЛЕДЕНЦИ', 'ОСВЕЖАЮЩИЕ ЛЕДЕНЦЫ'),
            ('РИС КРУГЛОЗЕРНЫИ', 'РИС КРУГЛОЗЕРНЫЙ'),
            ('КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТИИ', 'КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫЙ'),
        ):
            with self.subTest(raw=raw):
                self.assertEqual(fix_name(raw), expected)

    def test_mixed_script_and_brand(self):
        for raw in ('COYC ШPИPA4A', 'COYС ШPИPA4A'):
            self.assertEqual(fix_name(raw + ' LUCKY TIGER'), 'СОУС ШРИРАЧА LUCKY TIGER')
        self.assertEqual(fix_name('TWIX LOVE IS'), 'TWIX LOVE IS')

    def test_context_not_global(self):
        self.assertEqual(fix_name('ФАРИ'), 'ФАРИ')
        self.assertEqual(fix_name('СИР'), 'СИР')
        self.assertEqual(fix_name('БОМ'), 'БОМ')

    def test_marking_suffix(self):
        for suffix in ('[H+] 9524', '[M] 9209', '[M1+]4708', '[1+]4708'):
            self.assertEqual(fix_name('СЫР ТИЛЬЗИТЕР 400Г ' + suffix), 'СЫР ТИЛЬЗИТЕР 400Г')

    def test_preserve_other_codes(self):
        for raw in ('СЫР 400Г 9524', 'СЫР [XL] 9524', 'СЫР [H+] 95245', 'СЫР [H+] 9524 400Г'):
            self.assertEqual(fix_name(raw), raw)

    def test_preserve_macaroni_phrase(self):
        self.assertEqual(fix_name('МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА'), 'МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА')

    def test_raw_and_financial_fields(self):
        item = parse_product_row('СИР ТИЛЬЗИТЕР 400Г [H+] 9524 1.000ШТ. X 349.99 349.99')
        self.assertEqual(item['name_raw'], 'СИР ТИЛЬЗИТЕР 400Г [H+] 9524')
        self.assertEqual(item['name'], 'СЫР ТИЛЬЗИТЕР 400Г')
        self.assertEqual((item['quantity'], item['price'], item['total']), (1.0, 349.99, 349.99))


if __name__ == '__main__':
    unittest.main()
