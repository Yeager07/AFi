# ============================================================
# test_arithmetic.py — регрессии арифметики AFi v3.9
# Сохранённые OCR-строки товарных зон и оплаты без реквизитов.
# ============================================================
import unittest
from decimal import Decimal
from extract_items import (parse_structured_items, parse_product_row,
                           find_total, aggregate_duplicates)
from test_parser import calculation_metrics, item_warnings


def rows(lines):
    return [[{'text': text} for text in row] for row in lines]


MONETKA_15 = [['000 "ДИОНИС', '-', '2"'],
 ['620078, Г. ЕКАТЕРИНБУРГ,', 'yn.', 'МАЛЫШЕВА, Д. 156, ПОМЕЦ. 1'],
 ['КАССОВЫЙ ЧЕК П', 'ПРИХОД'],
 ['4EK: 102.92.109'],
 ['НАИМЕНОВАНИЕ', 'HAC', 'КОЛ-ВО', 'ЦЕHA', 'СТОИМОСТЬ'],
 ['ПЕВРОВЫЙ ЛИСТ ПП 10Г. ПРИ НДС22%', '1.000ШТ. X', '49.99', '49.99'],
 ['[h+] 3022'],
 ['МЕРМЕЛАД ЧУПА ЧУПС РОЛПСИ НДС22Ъ', '1.000ШТ. X', '139.99', '139.99'],
 ['[N+] 1887'],
 ['ПЕЧЕНЬЕ ПОСИДЕЛКМНО ОВСЯНО НДС22%', '1.000ШГ. X', '89.99', '89.39'],
 ['БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10%', '1.00ОШТ. X', '74.99', '74.39'],
 ['МЕКАРОННИЕ ИЗДЕЛИЯ МАКФЙ В НДС10%', '1.000ШТ. X', '69.99', '69.9'],
 ['ПЕЧЕНЬЕ ЧОКО БОМ К/У 45Г. НДС22%', '2.00ОШТ. X', '44.99', '63.95'],
 ['СГУРТ ПИТЬЕВОЙ ИРБИТСКИЙ НДС10%', '1.00ОШТ. X', '94.99', '94.39'],
 ['[H+] 4282'],
 ['ИСГУРТ ПИТЬЕВОЙ КЛУБНИКА 2 НДС10%', '1.000ШТ. X', '94.99', '94.5'],
 ['[M+] 8108'],
 ['ХОТСТЕРЫ 25ОГ. ГОРЯЧАЯ ШТУ НДС10%', '1.000ШT. X', '159.99', '154.1'],
 ['ЧЕБУПИЦЦА ПЕППЕРОНИ 25ОГ.', 'HAC10%', '1.000ШТ. X', '159.99', '159.89'],
 ['ФЕРШ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10%', '1.00ОШТ. X', '199.99', '199.99'],
 ['СОСИСКИ ПОДКОПЧЕННЫЕ С БЕК НДС1О%', '1.000ШТ. X', '169.99', '169.99'],
 ['СНР ТИЛЬЗИТЕР 45 200Г. БЕ НДС10%', '1.000ШT. X', '189.99', '189.40'],
 ['[M+] 7121'],
 ['.1584.86'],
 ['ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10Ъ....', '.110.44'],
 ['CУMHA HDC 22%..', '..66.71'],
 ['СГЛАТА: БЕЗНАЛИЧНИМИ......', '1584.86'],
 ['СКИДКА: ОТ 2 ШГ ИУЧНЫЕ КОНДИТЕРСКИЕ ИЗДЕЛИЯ.', '..30.00'],
 ['CYММА СКИДОК:...', '..30.00']]

MONETKA_5 = [['000 "ДИОНИС - 2"'],
 ['КАССОВИИ ЧЕК ПРИХОД'],
 ['4EK: 102.110.65'],
 ['HAC', 'КОЛ-BО', 'ЦЕHA', 'СТОИМОСТЬ'],
 ['МОГУРТ ПИТЬЕОДИ ИРБИТСКИЙ', 'HAC10', '1.000T. X', '94.99', '94.99'],
 ['(+] 0510'],
 ['МИНИ КРУАССАНЫ С КРЕМОМ ВА НАСТО', '1.000UT. X', '159.99', '159.99'],
 ['ЬАТОН МОЛОЧНЫЙ НАРЕЗКЯ П/П НАСТ0В', '1.000UT.X', '74.99', '74.99'],
 ['МАКАРОНННЕ ИЗДЕРИЯ МАКОЙ В НАС10В', '1.000UT. X', '69.99', '69.99'],
 ['ЯЦО КУРИНОЕ СТ/СО УПАК. 1 НДСТ08', '1.000UT. X 139.99', '139.99'],
 ['..539.95'],
 ['ВАПИЧАЯ НАЛОГИ: СУММА НДС 10В...', '..49.09'],
 ['ОПЛАТА: БЕЗНАЛИЧНЫМИ...*.', '..539.95']]

MONETKA_7 = [['19:42', '463'],
 ['AFi'],
 ['Фото чека'],
 ['Добавить операцию'],
 ['Последние операции', 'Выбрать'],
 ['000 "ДИОНИС - 2"'],
 ['620078, Г. ЕКАТЕРИНБУРГ. УЛ. МАЛЫШЕВА. А. 156, ПОМЕЦ. 1'],
 ['4EK: 101.73.189', 'КАССОВЫЙ ЧЕК ПРИХОД'],
 ['НАИМЕНОВАНИЕ', 'HAC', 'КОЛ-ВО', 'ЦЕHA', 'СТОИМОСТЬ'],
 ['РИС КРУГЛОЗЕРНИ УВЕЛКА К/ НДС103',
  'КРУПА ГРЕЧНЕВАЯ ЯДРИЦА УВЕ НДС10Ъ',
  '1.000ШТ.X',
  '1.000ШТ. X',
  '89.99',
  '69.99',
  '89.99',
  '69.99'],
 ['МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА В НДС10',
  'БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10',
  '1.000ШТ.X',
  '1.000UT.X',
  '74.99',
  '69.99',
  '74.99',
  '69.99'],
 ['ЯИЦО КУРИНОЕ С1/СО УПАК. 1 НДС10', '1.000ШТ. X', '119.99', '119.99'],
 ['КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫИ НДС10',
  'ЯБЛОКО ГОЛДЕН, КГ',
  'HAC10%',
  '1.000UT.X',
  '0.958KG X',
  '159.99',
  '149.99',
  '159.99',
  '143.69'],
 ['ФАРИ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10Е', '1.000ШТ.X', '199.99', '199.99'],
 ['СМЕСЬ МАГГИ НА ВТОРОЕ НЕЖН НДС22%', 'ИТОГ:.', '1.000ШТ.X', '84.99', '1013.61', '84.99'],
 ['ВКЛНЧАЯ НАЛОГИ: СУМНА НДС 10г.', '.84.41'],
 ['ОПЛАТА: БЕЗНАЛИЧНЫМИ..', 'СУМНА НAС 223.', '.1013.61', '.15.33']]

class ArithmeticTests(unittest.TestCase):
    def test_monetka_15(self):
        data = rows(MONETKA_15)
        items = parse_structured_items(data)
        total, _ = find_total(data)
        self.assertEqual(total, 1584.86)
        self.assertEqual(len(items), 13)
        self.assertEqual([i['quantity'] for i in items], [1,1,1,1,1,2,1,1,1,1,1,1,1])
        self.assertEqual(item_warnings(items), [])
        self.assertEqual(calculation_metrics(items, total)['calculated_sum'], 1584.86)
        self.assertFalse(calculation_metrics(items, total)['internal_warning'])
        self.assertEqual(items[5]['total_raw'], 63.95)
        self.assertEqual(items[5]['total'], 89.98)

    def test_monetka_5_tax_not_product(self):
        data = rows(MONETKA_5)
        items = parse_structured_items(data)
        self.assertEqual(len(items), 5)
        self.assertEqual(find_total(data)[0], 539.95)
        self.assertEqual(calculation_metrics(items, 539.95)['calculated_sum'], 539.95)

    def test_monetka_7_unresolved(self):
        data = rows(MONETKA_7)
        items = parse_structured_items(data)
        self.assertEqual(len(item_warnings(items)), 3)
        self.assertTrue(calculation_metrics(items, None)['internal_warning'])

    def test_piece_quantity_not_inferred_from_discount(self):
        item = parse_product_row('ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00')
        self.assertEqual((item['quantity'], item['price'], item['total']), (1,100,90))
        self.assertTrue(item_warnings([item]))

    def test_weight_quantity_unchanged(self):
        item = parse_product_row('БАНАНЫ НДС22% 1.258КГ X 139.99 176.11')
        self.assertEqual((item['quantity'], item['price'], item['total']), (1.258,139.99,176.11))

    def test_confirmed_discount_not_overwritten(self):
        data = rows([['НАИМЕНОВАНИЕ'], ['ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00'],
                     ['90.00'], ['ВКЛЮЧАЯ НАЛОГИ'], ['ОПЛАТА: БЕЗНАЛИЧНЫМИ 90.00']])
        items = parse_structured_items(data)
        self.assertEqual(find_total(data)[0], 90)
        self.assertEqual(items[0]['total'], 90)
        self.assertNotIn('total_raw', items[0])
        self.assertTrue(calculation_metrics(items,90)['internal_warning'])

    def test_payment_without_corroboration(self):
        data = rows([['НАИМЕНОВАНИЕ'], ['ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00'],
                     ['ВКЛЮЧАЯ НАЛОГИ'], ['ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00']])
        self.assertIsNone(find_total(data)[0])
        self.assertEqual(parse_structured_items(data)[0]['total'],90)

    def test_mixed_payment_rejected(self):
        data = rows([['НАИМЕНОВАНИЕ'], ['100.00'], ['ВКЛЮЧАЯ НАЛОГИ'],
                     ['ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00'], ['НАЛИЧНЫМИ 20.00']])
        self.assertIsNone(find_total(data)[0])

    def test_explicit_total_priority(self):
        data = rows([['НАИМЕНОВАНИЕ'], ['ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00'],
                     ['ИТОГ 90.00'], ['100.00'], ['ВКЛЮЧАЯ НАЛОГИ'],
                     ['ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00']])
        self.assertEqual(find_total(data)[0],90)
        # Явный итог сохраняется для диагностики, но противоречивая оплата
        # не должна превращаться в расход.
        self.assertEqual(parse_structured_items(data), [])

    def test_internal_warning_without_total(self):
        item = dict(quantity=1,price=100,total=90)
        metrics = calculation_metrics([item],None)
        self.assertTrue(metrics['internal_warning'])
        self.assertEqual(metrics['internal_diff'],10)
        self.assertIsNone(metrics['calculated_diff'])

    def test_raw_total_aggregation(self):
        a = dict(name='Товар А',quantity=1,price=100,total=100,total_raw=90)
        b = dict(name='Товар А',quantity=1,price=100,total=100)
        result = aggregate_duplicates([a,b])[0]
        self.assertEqual(result['total_raw'],190)
        self.assertEqual(result['total'],200)


if __name__ == '__main__':
    unittest.main()
