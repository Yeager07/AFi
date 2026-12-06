import unittest
from extract_items import parse_fastfood_order, parse_fastfood_fiscal, parse_structured_items

# Архивные OCR-строки: сохранена структура, фискальные номера заменены.
HEADER = ['БУРГЕР РУС', 'BurgerKing N 0000', 'ЗАКА3', 'N 000000 N KKT000000', 'Смена N 1']
FOOTER = ['Форма расчёта: безналичная оплата', 'N KKT: 0000000000000000']
ORDER1 = HEADER + [
    'Острый Воппер HДC 1 299.99P', '22ψ',
    'Картофель Деревенский HДC 1 220P', 'стандартный 22%',
    'Соус Лобстер Сливочный 22% 1 64.99P',
    'Эвервесс Кола Ваниль в HДC 1 90P', '6ут. 0,5л 2.27',
    'Куриный Воппер с 1 162.6P', 'соусом 4 Сыра 22%',
    'Наггетсы (6 шт.) HДC 1 184.73P', '10%',
    'Соус Сырный 2.27 1 52.73P',
    'Эвервесс Кола 6/с в 1 209.92 ₽', '6ут. 0,5л 22%',
    'Доставка HДC 1 169.99 P', '22%',
    'Сервисный сбор HДC 1 17P', '229',
    'СУММА НДС 22% 237.53P', 'СУММА НДС 10% 16.79 ₽', 'итого 1501.95₽',
] + FOOTER
ORDER2 = HEADER + [
    'Воппер с соусом HДC 1 319.99₽', 'Пармезан 22%', 'HДC',
    'Наггетсы (9 шт.) 1 159.99 P', '10%',
    'Картофель Деревенский HДC', '1 179.99 P', 'стандартный 22%',
    'Воппер с соусом 1 319.99 P', 'Пармезан 2.2%',
    'Эвервесс Кола 6/с', '1 179.99 P', 'стандарт о,5 22%',
    'Приправа Острая Штука HДC 1 39.99P', '22%',
    'CYMMA НДC 22% 187.53₽', 'СУMMA НДС 10% 14.54 ₽', 'ИТОГО 1199.94 P', 'Сохранить чек',
]
FISCAL = [
    '3AKA3 K000', '000 БУРГЕР PYC', 'Mecto 0000 Ресторан "Бургер Кинг"',
    'Эвервeсс Кола я стандарт T 0,5', 'HAC 22% 184.99*1T.= 184.99',
    'Острый Двойной Куриный Воппер р с сыром', 'HOC 22% 489.992T.= 979.98',
    'Острый Картофель Деревенский стандартный', 'HAC 22% 204.99*1шT.= 204.99',
    'Наггетсы (6 шт.) HAC 10% 109.99*1шT.= 109.99',
    'ИТОГ 1479.95', 'БЕЗНАЛИЧНЫМИ 1479.95', 'СУММА НДС 10% 10.00',
    '0000000000000000 ПРИХОД', 'PH KKT 0000000000000000',
]
ORDER4 = [s.replace('1 17P', '1 47P').replace('22ψ', '22%').replace('6ут. 0,5л 22%', '6ут. о,5л 22%') for s in ORDER1]


def rows(lines):
    return [[{'text': s}] for s in lines]


def replace(lines, old, new):
    return [s.replace(old, new) for s in lines]


class FastfoodTests(unittest.TestCase):
    def test_order1(self):
        items = parse_structured_items(rows(ORDER1))
        self.assertEqual(len(items), 10)
        self.assertAlmostEqual(sum(x['total'] for x in items), 1501.95, places=2)
        self.assertEqual((items[-2]['name'],items[-2]['total']), ('Доставка',169.99))
        self.assertEqual((items[-1]['name'],items[-1]['total'],items[-1]['total_raw']), ('Сервисный сбор',47,17))
        self.assertEqual(items[1]['name'], 'Картофель Деревенский стандартный')
        self.assertIn('6ут.',items[3]['name_raw'])
        self.assertIn('бут.',items[3]['name'])

    def test_order2(self):
        items = parse_structured_items(rows(ORDER2))
        self.assertEqual(len(items), 5)
        self.assertAlmostEqual(sum(x['total'] for x in items),1199.94,places=2)
        self.assertEqual((items[0]['name'],items[0]['quantity'],items[0]['price'],items[0]['total']), ('Воппер с соусом Пармезан',2,319.99,639.98))
        self.assertEqual(len(parse_fastfood_order(rows(ORDER2))),6)

    def test_fiscal(self):
        items = parse_structured_items(rows(FISCAL))
        self.assertEqual(len(items),4)
        self.assertAlmostEqual(sum(x['total'] for x in items),1479.95,places=2)
        self.assertEqual((items[1]['quantity'],items[1]['price'],items[1]['total']), (2,489.99,979.98))
        self.assertTrue(items[1]['name'].endswith('Воппер с сыром'))

    def test_order4(self):
        items = parse_structured_items(rows(ORDER4))
        self.assertEqual(len(items),10)
        self.assertEqual(items[-1]['total'],47)
        self.assertNotIn('total_raw',items[-1])

    def test_wrong_tax(self):
        self.assertEqual(parse_fastfood_order(rows(replace(ORDER1,'237.53P','232.12P'))),[])

    def test_wrong_total(self):
        self.assertEqual(parse_fastfood_order(rows(replace(ORDER1,'1501.95','1601.95'))),[])

    def test_extra_amount(self):
        data=ORDER1[:]
        data.insert(data.index('СУММА НДС 22% 237.53P'),'12.00P')
        self.assertEqual(parse_fastfood_order(rows(data)),[])

    def test_no_tax(self):
        self.assertEqual(parse_fastfood_order(rows([s for s in ORDER1 if not s.startswith('СУММА НДС')])),[])

    def test_no_fiscal(self):
        self.assertEqual(parse_fastfood_order(rows([s for s in ORDER1 if 'KKT' not in s])),[])
        self.assertEqual(parse_fastfood_fiscal(rows([s for s in FISCAL if 'KKT' not in s])),[])

    def test_wrong_payment(self):
        self.assertEqual(parse_fastfood_fiscal(rows(replace(FISCAL,'БЕЗНАЛИЧНЫМИ 1479.95','БЕЗНАЛИЧНЫМИ 1479.90'))),[])
        self.assertEqual(parse_fastfood_order(rows(ORDER4+['БЕЗНАЛИЧНЫМИ 1500.95'])),[])

    def test_mixed_payment(self):
        self.assertEqual(parse_fastfood_fiscal(rows(FISCAL+['НАЛИЧНЫМИ 1.00'])),[])
        self.assertEqual(parse_fastfood_order(rows(ORDER4+['НАЛИЧНЫМИ 1.00','БЕЗНАЛИЧНЫМИ 1500.95'])),[])

    def test_wrong_arithmetic(self):
        self.assertEqual(parse_fastfood_fiscal(rows(replace(FISCAL,'489.992T.','489.993T.'))),[])

    def test_duplicate_total(self):
        self.assertEqual(parse_fastfood_order(rows(ORDER4+['ИТОГ 1501.95₽'])),[])
        self.assertEqual(parse_fastfood_fiscal(rows(FISCAL+['ИТОГ 1479.95'])),[])

    def test_refund(self):
        self.assertEqual(parse_fastfood_order(rows(ORDER4+['ВОЗВРАТ'])),[])
        self.assertEqual(parse_fastfood_fiscal(rows(FISCAL+['ВОЗВРАТ'])),[])


if __name__ == '__main__':
    unittest.main()
