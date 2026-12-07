"""Защита восстановления OCR AFi v3.12.7.3.

Используются синтетические блоки и существующие обезличенные фикстуры.
Проверяем итоговый результат, а для геометрии также отдельные методы.
"""
import copy
import unittest

import extract_items as parser
from test_discount_phone import BLOCKS as DISCOUNT_PHONE
from test_fiscal_markers import PHONE_13
from test_order_form_phone import PHONE1, PHONE2
from test_standard_table_recovery import FIXTURES as STANDARD_TABLE
from test_weak_discount_blocks import FIXTURES as DISCOUNT_TABLE
from test_weak_totals import MAGNIT_1


def block(text, x, y, width=100, height=40, confidence=.9):
    return dict(text=text, confidence=confidence,
                bbox=[[x, y-height/2], [x+width, y-height/2],
                      [x+width, y+height/2], [x, y+height/2]])


def y_center(b):
    return sum(y for x, y in b['bbox']) / len(b['bbox'])


def shift(b, dx=0, dy=0):
    b['bbox'] = [[x+dx, y+dy] for x,y in b['bbox']]


def recovered(rows, field='marker_recovered'):
    return [b for row in rows for b in row if b.get(field)]


def fake_item():
    return dict(name='Товар', name_raw='Товар', quantity=1., price=999., total=999.)


class OcrRecoveryGuardTests(unittest.TestCase):
    def test_raw_blocks_unchanged(self):
        blocks = copy.deepcopy(PHONE_13)
        original = copy.deepcopy(blocks)
        rows = parser.group_into_rows(blocks)
        self.assertEqual(blocks, original)
        self.assertEqual(parser.group_into_rows(blocks), rows)
        self.assertEqual(parser.find_total(rows)[0], 89.99)
        self.assertEqual(len(recovered(rows)), 1)

    def test_untrusted_total_metadata(self):
        blocks = [block('НАИМЕНОВАНИЕ', 0, 20, 300),
                  block('ИТОГ', 0, 100, confidence=.2)]
        blocks[1].update(marker_recovered=True, confirmed_total=999.)
        rows = parser.group_into_rows(blocks)
        self.assertEqual(recovered(rows), [])
        self.assertIsNone(parser.find_total(rows)[0])
        self.assertEqual(parser.parse_structured_items(rows), [])

    def test_untrusted_discount_metadata(self):
        blocks = [block('НАИМЕНОВАНИЕ', 0, 20, 300)]
        blocks[0]['discount_confirmation'] = {'item': fake_item(), 'source': 'ИТОГ'}
        rows = parser.group_into_rows(blocks)
        self.assertEqual(parser.parse_discount_products(rows), [])
        self.assertIsNone(parser.find_total(rows)[0])
        self.assertEqual(parser.parse_structured_items(rows), [])

    def test_untrusted_order_metadata(self):
        blocks = [block('Бланк-Заказ', 0, 20, 300),
                  block('Оплачен', 0, 80), block('Товары', 0, 140)]
        blocks[0]['order_form_items'] = [fake_item()]
        rows = parser.group_into_rows(blocks)
        self.assertEqual(parser.detect_receipt_type(rows), 'form')
        self.assertEqual(parser.parse_structured_items(rows), [])

    def test_recalculate_metadata_for_real_receipt(self):
        blocks = copy.deepcopy(MAGNIT_1)
        original_rows = parser.group_into_rows(copy.deepcopy(blocks))
        expected = parser.parse_structured_items(original_rows)
        blocks[0].update(marker_recovered=True, confirmed_total=999.,
                         weak_table_candidates=[], order_form_items=[fake_item()],
                         discount_confirmation={'item': fake_item(), 'source': 'ИТОГ'},
                         purchase_name_raw='Неисходное название')
        rows = parser.group_into_rows(blocks)
        self.assertEqual(rows, original_rows)
        self.assertEqual(parser.parse_structured_items(rows), expected)
        self.assertEqual(parser.find_total(rows)[0], 729.99)

    def test_same_money_block_cannot_confirm_total_and_payment(self):
        blocks = [block('КАССОВЫЙ ЧЕК ПРИХОД', 0, 20, 400),
                  block('ИТ0Г', 0, 100, 100, 60, .55),
                  block('НАЛОГИ НДС', 0, 115, 300, 20),
                  block('ОПЛАТА: БЕЗНАЛИЧНЫМИ', 0, 130, 300, 60),
                  block('100.00', 400, 115)]
        self.assertEqual(parser._repair_fiscal_total_blocks(blocks), blocks)
        rows = parser.group_into_rows(blocks)
        self.assertEqual(recovered(rows), [])
        self.assertEqual(parser.parse_structured_items(rows), [])

    def test_payment_amount_overlapping_label(self):
        blocks = [block('КАССОВЫЙ ЧЕК ПРИХОД', 0, 20, 400),
                  block('ИТ0Г', 0, 100, 100, 60, .55),
                  block('100.00', 150, 100),
                  block('НАЛОГИ НДС', 0, 150, 300, 20),
                  block('ОПЛАТА: БЕЗНАЛИЧНЫМИ', 0, 200, 300, 60),
                  block('100.00', 150, 200)]
        self.assertEqual(parser._repair_fiscal_total_blocks(blocks), blocks)
        self.assertEqual(recovered(parser.group_into_rows(blocks)), [])

    def test_weak_total_payment_overlapping_label(self):
        blocks = copy.deepcopy(MAGNIT_1)
        # Сумма оплаты по-прежнему справа от начала метки, но внутри её bbox.
        payment = max((b for b in blocks if b['text']=='729.99'), key=y_center)
        shift(payment, dx=-270)
        self.assertEqual(parser._repair_weak_total_blocks(blocks), blocks)
        self.assertEqual(recovered(parser.group_into_rows(blocks)), [])

    def test_repeated_fiscal_marker(self):
        blocks = copy.deepcopy(PHONE_13)
        blocks.append(copy.deepcopy(next(b for b in blocks if b['text']=='ИТ0Г:..')))
        self.assertEqual(recovered(parser.group_into_rows(blocks)), [])

    def test_repeated_weak_total_marker(self):
        blocks = copy.deepcopy(MAGNIT_1)
        blocks.append(copy.deepcopy(next(b for b in blocks if b['text']=='ИТО')))
        self.assertEqual(recovered(parser.group_into_rows(blocks)), [])

    def test_matching_but_conflicting_discount_total_and_payment(self):
        blocks = copy.deepcopy(DISCOUNT_PHONE)
        for b in blocks:
            if b['text']=='129.90' or (b['text']=='129.99' and y_center(b)>1200):
                b['text']='139.99'
        self.assertIsNone(parser._recover_discount_total(blocks))
        self.assertEqual(parser.parse_structured_items(parser.group_into_rows(blocks)), [])

    def test_form_payment_wrong_column(self):
        for fixture in (PHONE1, PHONE2):
            with self.subTest(fixture=fixture[0]['text']):
                blocks = copy.deepcopy(fixture)
                marker = next(b for b in blocks if parser.normalize_header(b['text'])=='ОПЛАТЫ')
                for b in blocks:
                    if y_center(b)>y_center(marker) and b['text'].isdigit():
                        shift(b, dx=-250)
                self.assertEqual(parser.parse_structured_items(parser.group_into_rows(blocks)), [])

    def test_form_weak_negative_status(self):
        blocks = copy.deepcopy(PHONE1)
        status = next(b for b in blocks if b['text']=='Оплачн')
        blocks.append(dict(status, text='НЕ ОПЛАЧЕН', confidence=.45))
        self.assertEqual(parser.parse_structured_items(parser.group_into_rows(blocks)), [])

    def test_fastfood_weak_name_cannot_be_used_twice(self):
        rows = [[block('МЕСТО РАСЧЕТОВ БУРГЕР КИНГ', 0, 20, 400)],
                [dict(block('КУРИНЫЙ С', 0, 100, 200), x_min=0)],
                [dict(block('КУРИНЫЙ С', 0, 120, 200), x_min=0)],
                [block('ИТОГ 100.00', 0, 200)],
                [block('ПРИХОД', 0, 250)], [block('РН ККТ', 0, 300)]]
        weak = block('сыром', 205, 110, confidence=.55)
        self.assertEqual(parser._recover_fastfood_names(rows, [weak]), rows)

    def test_discount_weak_name_cannot_be_used_twice(self):
        blocks = copy.deepcopy(DISCOUNT_TABLE[1])
        rows = parser.group_into_rows(blocks)
        # Убираем штатные восстановления, затем совмещаем геометрию двух
        # разных товарных строк. У них остаются исходные разные расчёты.
        indices = [i for i,row in enumerate(rows) if recovered([row], 'name_recovered')]
        self.assertEqual(len(indices), 2)
        for i in indices:
            rows[i] = [b for b in rows[i] if not b.get('name_recovered')]
        first, second = [rows[i][0] for i in indices]
        second.update(bbox=copy.deepcopy(first['bbox']), x_min=first['x_min'], y_center=first['y_center'])
        weak = [b for b in blocks if b['text']=='Огурцы']
        self.assertEqual(parser._recover_weak_product_names(rows, weak), rows)

    def test_standard_table_weak_name_cannot_be_used_twice(self):
        blocks = copy.deepcopy(STANDARD_TABLE[0])
        rows = parser.group_into_rows(blocks)
        weak = [b for b in blocks if .5 <= b['confidence'] < .6]
        self.assertTrue(parser._recover_standard_table(rows, weak))
        # Вторая товарная строка теряет имя, её геометрия становится
        # неотличима от первой при поиске единственного слабого имени.
        first = rows[2][0]
        rows[4] = rows[4][1:]
        rows[4][0].update(bbox=copy.deepcopy(first['bbox']), x_min=first['x_min'], y_center=first['y_center'])
        self.assertEqual(parser._recover_standard_table(rows, weak), [])

    def test_preserve_valid_names(self):
        for name in ('ЛИМОН', 'ПАСТИЛА', 'ПЕЧЕНЬ', 'МОЛОЧКО', 'САЛЮТ', 'ЛЕНТЫ'):
            with self.subTest(name=name):
                items = parser.parse_structured_items([
                    [{'text':'КАССОВЫЙ ЧЕК'}], [{'text':'ПРИХОД'}],
                    [{'text':'НАИМЕНОВАНИЕ'}],
                    [{'text':f'{name} 1ШТ. X 100.00 100.00'}],
                    [{'text':'ИТОГ 100.00'}]])
                self.assertEqual(len(items), 1)
                self.assertEqual(items[0]['name'], name)
                self.assertEqual(items[0]['name_raw'], name)
                self.assertEqual(items[0]['total'], 100.)

    def test_ambiguous_fuzzy_name(self):
        # САЛАР одинаково близко к САХАР и САЛАТ.
        self.assertEqual(parser.fix_name('САЛАР'), 'САЛАР')
        self.assertEqual(parser.fix_name('НОГУРТ'), 'ЙОГУРТ')


if __name__ == '__main__':
    unittest.main()
