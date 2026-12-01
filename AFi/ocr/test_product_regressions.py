# ============================================================
# Регрессии товарных чеков из логов телефона (v3.8.1).
# Служебные реквизиты опущены; товарные строки сохранены.
# ============================================================
import unittest
from extract_items import parse_structured_items, find_total, parse_product_row, fix_name
from test_parser import calculation_metrics


def rows(lines):
    return [[{'text': text} for text in row] for row in lines]


CHIJIK = rows([
    ['КАССОВЫЙ ЧЕК/ПРИХОД'],
    ['цена до скидки', 'скидка', 'КОЛ-BО', 'ИТОГО'],
    ['2127 СВЕТ.СЫР ГОЛЛАНДСКИЙ 45% 1КГ'],
    ['HAC 10%', '749.00', '749.00', '0.321KΓ', '240.43'],
    ['3792 МИОРЕ СОУС ЯПОНСКИЙ СОЕВ.250МЛ'],
    ['HAC 22%', '59.00', '59.00', '1WT.', '59.00'],
    ['2630 ДАН.ПР., ТВ.ХР. ШАР. 130Г'],
    ['HAC 10%', '53.00', '53.00', '1WT.', '53.00'],
    ['9934 ДАН.ПР. ТВ.ХР. ШАР.130Г'],
    ['HAC 10%', '53.00', '53.00', '1WT.', '53.00'],
    ['9035 ДАН.ПР. ТВ.6Р.ШОК.130Г'],
    ['HAC 10%', '53.00', '53.00', '1WT.', '53.00'],
    ['HAC 10%', '5560 ДАН.ПР. ТB.БР.ШОК. 130Г', '1WT.', '53.00'],
    ['53.00', '53.00'],
    ['ПАПА М.СОСИС. ФИР. Вар. КАт.В 450г', 'HAC 10%', '139.00', '1WT.', '139.00'],
    ['139.00'],
    ['ПАПА М. КОЛБ. АРОМ. С ЧЕС.П/К 420Г', 'HAC 10%', '159.00', '1WT.', '159.00'],
    ['159.00'],
    ['ЯБЛОКИ ГОЛДЕН 1КГ'],
    ['HAC 10%', '109.00', '109.00', '0.868KG', '94.61'],
    ['ТWIХ Печен. сах.кар.мол. шок.165г'],
    ['HAC 22%', '139.00', '139.00', '1WT.', '139.00'],
    ['5351 ИНДАНА ПЕРЕЦ КРАСНЫй МОЛОТ. 15Г'],
    ['HAC 22%', '34.00', '34.00', '1WT.', '34.00'],
    ['3697 ИНДАНА ПРИПРАВА ХМЕЛИ-СУНЕЛИ1.5Г'],
    ['HAC 22%', '34.00', '34.00', '1WT.', '34.00'],
    ['1486 индана Приправа д/картофеля 15г'],
    ['HAC 22%', '34.00', '34.00', '1WT.', '34.00'],
    ['4757 ФООДF.ПрипраВа для мясА 30г'],
    ['HAC 22%', '29.00', '29.00', '1WT.', '29.00'],
    ['1871 ФООДF.ПрипраВа для КУР/ИНд. 30Г'],
    ['HAC 22%', '29.00', '29.00', '1WT.', '29.00'],
    ['2125 ИНД. ПРИПР. СМЕСЬ ПЕРЦЕВ 15Г'],
    ['HAC 22%', '34.00', '34.00', '1WT.', '34.00'],
    ['ЩЕД.ГОД Кислота Лим.Пищ. МоН.80Г'],
    ['HAC 22%', '29.00', '29.00', '1WT.', '29.00'],
    ['чижик Зажигалка Хнов500l'],
    ['HAC 22%', '29.00', '29.00', '1WT.', '29.00'],
    ['8339 МІУІ.СОУС КАВ. ЖГУЧИЙ ЧИЛИ 20ОГ'],
    ['HAC 22%', '59.00', '59.00', '1WT.', '59.00'],
    ['KOНF. ДЕСEPТ МОР.СЫР-СЛ. КР.500г'],
    ['HAC 22%', '499.00', '499.00', '1WT.', '499.00'],
    ['ВЕРНЕР КоЛБ. ШАШ.СВ.К.6 ОХл. 400г'],
    ['HAC 10%', '149.00', '149.00', '2WT.', '298.00'],
    ['ИТОГ', '2151.04'],
])

MONETKA = rows([
    ['НАИМЕНОВАНИЕ', 'HAC', 'ЦЕHA', 'СТОИНОСТЬ'],
    ['ЯЙЦО КУРИНОЕ С1/СО УПАК. 1 НДСТ01', '1.000T. X', '129.99', '129.99'],
    ['ПЕЧЕНЬЕ ЧОКО БОМ К/У 45Г. НДС22*', '2.000T. X', '44.99', '89.98'],
    ['LOUE IS OCBEXANUME KONOETH HAC22% 1.00OUT. X', '99.99', '99.99'],
    ['ГРУДКА ЦЫПЛЕНКА-БРОИЛЕРА О НДС10 0.954КГ Х', '339.99', '324.35'],
    ['МОЛОКО ПИТЬЕВОЕ ПАСТЕРИЗОВ НДС10Ъ 1.О0ООШТ. Х', '104.99', '104.99'],
    ['[M+] 6878'],
    ['БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10', '1.000ШT. X', '74.99', '74.99'],
    ['БАНАНЫ ЭКВАДОР. КГ', 'HAC22%', '1.258KX', '139.99', '176.11'],
    ['ЙОГУРТ ПИТЬЕВОЙ ПЕЧЕНАЯ ГР НДС10%', '1.000ШТ. X', '94.99', '94.99'],
    ['[H+] 7639'],
    ['СОСИСКИ ВЕНСКИЕ В/У 280Г. НДС10%', '2.00ОШТ. X', '129.99', '259.98'],
    ['ЧЕБУПИЦЦА ПЕППЕРОНИ 25ОГ. НДС10%', '1.000ШТ. X', '159.99', '159.99'],
    ['ХОТСТЕРЫ 25ОГ. ГОРЯЧАЯ ШТУ НДС10%', '1.000UT. X', '159.99', '159.99'],
    ['ХИНКАЛИ ВЕЛИКОСОЧНЫЕ КЛАСС НДС10Ъ', '1.000UT. X', '319.99', '319.99'],
    ['ИТОГ:', '.1995.34'],
    ['ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10Ъ..', '..148.11'],
    ['CYMMA HDC 22%..', '..66.02'],
    ['ОПЛАТА: БЕЗНАЛИЧНЫМИ...', '.1995.34'],
    ['СКИДКА: ОТ 2 ШТ МУЧНЫЕ КОНДИТЕРСКИЕ ИЗДЕЛИЯ..', '...30.00'],
    ['CYМMA СКИДОK:..', '..30.00'],
])


class ProductRegressionTests(unittest.TestCase):
    def test_chijik_phone(self):
        items = parse_structured_items(CHIJIK)
        self.assertEqual(len(items), 21)
        self.assertFalse(any(i['name'] == 'Товар' for i in items))
        spice = next(i for i in items if 'ХМЕЛИ-СУНЕЛИ' in i['name'])
        self.assertEqual((spice['quantity'], spice['price'], spice['total']), (1, 34, 34))
        self.assertIn('1.5Г', spice['name'])
        self.assertEqual(round(sum(i['total'] for i in items), 2), 2151.04)
        self.assertEqual(find_total(CHIJIK)[0], 2151.04)
        self.assertEqual(calculation_metrics(items, 2151.04)['calculated_sum'], 2151.04)

    def test_monetka_phone(self):
        items = parse_structured_items(MONETKA)
        self.assertEqual(len(items), 12)
        bananas = next(i for i in items if 'БАНАНЫ' in i['name'])
        self.assertEqual((bananas['quantity'], bananas['price'], bananas['total']), (1.258, 139.99, 176.11))
        self.assertNotIn('KX', bananas['name'])
        self.assertTrue(any('ЧОКО БОЙ' in i['name'] and 'ЧОКО БОМ' in i['name_raw'] for i in items))
        self.assertTrue(any(i['name'] == 'LOVE IS ОСВЕЖАЮЩИЕ КОНФЕТЫ' and i['name_raw'] == 'LOUE IS OCBEXANUME KONOETH' for i in items))
        self.assertEqual(round(sum(i['total'] for i in items), 2), 1995.34)
        self.assertEqual(find_total(MONETKA)[0], 1995.34)
        self.assertEqual(calculation_metrics(items, 1995.34)['calculated_sum'], 1995.34)

    def test_package_not_price(self):
        for package in ('1.5Г', '0.75КГ', '1.5Л', '0.33МЛ'):
            with self.subTest(package=package):
                self.assertIsNone(parse_product_row('ПРОДУКТ ' + package))
                item = parse_product_row('ПРОДУКТ ' + package + ' 1WT. 34.00 34.00')
                self.assertEqual(item['price'], 34)
                self.assertIn(package, item['name_raw'])

    def test_kx_needs_confirmation(self):
        item = parse_product_row('БАНАНЫ 1.258KX X 139.99 139.99')
        self.assertEqual(item['quantity'], 1)

    def test_phrase_scope(self):
        self.assertEqual(fix_name('БОМ'), 'БОМ')
        self.assertEqual(fix_name('ЧОКО БОМ'), 'ЧОКО БОЙ')
        self.assertEqual(fix_name('LOVE IS ОСВЕXANUME'), 'LOVE IS ОСВЕЖАЮЩИЕ')

    def test_calculation_warning(self):
        metrics = calculation_metrics([{'quantity': 1, 'price': 139.99, 'total': 176.11}], 176.11)
        self.assertEqual(metrics['calculated_diff'], -36.12)
        self.assertTrue(metrics['calculation_warning'])
        self.assertIsNone(calculation_metrics([], None)['calculated_diff'])

    def test_sum_without_intermediate_rounding(self):
        metrics = calculation_metrics([{'quantity': 0.333, 'price': 1}] * 3, 1)
        self.assertEqual(metrics['calculated_sum'], 1)
        self.assertFalse(metrics['calculation_warning'])


if __name__ == '__main__':
    unittest.main()
