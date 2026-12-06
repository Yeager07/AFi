# Регрессия: один товар с ценами до и после скидки.
import copy
import json
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
import extract_items as parser
from test_parser import run_receipt

# Реальные координаты и уверенность OCR; фискальные номера обезличены.
BLOCKS = [{'text': 'M',
  'confidence': 0.9616835713386536,
  'bbox': [[610, 668], [679, 668], [679, 707], [610, 707]]},
 {'text': 'EHA',
  'confidence': 0.8937967419624329,
  'bbox': [[356, 737], [447, 741], [444, 790], [354, 786]]},
 {'text': 'KOL-80',
  'confidence': 0.6605117321014404,
  'bbox': [[830, 735], [955, 733], [956, 780], [831, 783]]},
 {'text': 'ИТОГ',
  'confidence': 0.6717728972434998,
  'bbox': [[1133, 729], [1218, 726], [1220, 776], [1134, 779]]},
 {'text': 'ЦЕНА СО СКИДКОЙ',
  'confidence': 0.868910551071167,
  'bbox': [[487, 741], [786, 736], [787, 788], [488, 794]]},
 {'text': '2947 БURN НАП ЗНеРГЕТ ОРИГИНАЛЬНЫЙ С.449Л М6',
  'confidence': 0.6328809857368469,
  'bbox': [[350, 785], [1227, 770], [1228, 831], [351, 846]]},
 {'text': '1LT.',
  'confidence': 0.4980844259262085,
  'bbox': [[930, 826], [1013, 826], [1013, 877], [930, 877]]},
 {'text': '129.99',
  'confidence': 0.9511683583259583,
  'bbox': [[1102, 824], [1226, 820], [1228, 871], [1103, 875]]},
 {'text': '136.99',
  'confidence': 0.9969608187675476,
  'bbox': [[356, 837], [482, 837], [482, 889], [356, 889]]},
 {'text': '129.99',
  'confidence': 0.9735223650932312,
  'bbox': [[624, 835], [748, 830], [750, 882], [626, 887]]},
 {'text': '*-*0000',
  'confidence': 0.80829918384552,
  'bbox': [[856, 885], [1232, 885], [1232, 940], [856, 940]]},
 {'text': 'карта №',
  'confidence': 0.5129894614219666,
  'bbox': [[355, 907], [503, 907], [503, 954], [355, 954]]},
 {'text': '.0.0',
  'confidence': 0.8744940757751465,
  'bbox': [[1141, 934], [1234, 934], [1234, 984], [1141, 984]]},
 {'text': 'баланс бонусо',
  'confidence': 0.6395878195762634,
  'bbox': [[356, 958], [636, 953], [637, 997], [357, 1002]]},
 {'text': '7.00',
  'confidence': 0.9546687602996826,
  'bbox': [[1146, 995], [1237, 992], [1239, 1046], [1147, 1049]]},
 {'text': 'Скидка по Карте',
  'confidence': 0.8278993964195251,
  'bbox': [[355, 1019], [788, 1011], [789, 1059], [356, 1067]]},
 {'text': '136.99',
  'confidence': 0.9771163463592529,
  'bbox': [[1112, 1045], [1238, 1041], [1240, 1093], [1113, 1097]]},
 {'text': 'МТОГ 6Е3 СКИДОК',
  'confidence': 0.7651021480560303,
  'bbox': [[354, 1068], [658, 1062], [659, 1112], [355, 1117]]},
 {'text': '7.00',
  'confidence': 0.9679654240608215,
  'bbox': [[1056, 1096], [1220, 1092], [1221, 1143], [1057, 1146]]},
 {'text': 'СKИДKА',
  'confidence': 0.5003678798675537,
  'bbox': [[353, 1118], [597, 1115], [598, 1161], [354, 1164]]},
 {'text': '129.90',
  'confidence': 0.8765957951545715,
  'bbox': [[982, 1148], [1219, 1140], [1221, 1189], [983, 1197]]},
 {'text': 'MTOF',
  'confidence': 0.6714377403259277,
  'bbox': [[353, 1163], [529, 1163], [529, 1212], [353, 1212]]},
 {'text': 'БЕЗНАЛИЧНЫМИ',
  'confidence': 0.6367564797401428,
  'bbox': [[354, 1213], [602, 1209], [603, 1258], [355, 1262]]},
 {'text': '125.99',
  'confidence': 0.9486933350563049,
  'bbox': [[711, 1204], [836, 1198], [838, 1253], [714, 1259]]},
 {'text': 'ПPИХOД',
  'confidence': 0.4924982488155365,
  'bbox': [[358, 1587], [485, 1582], [487, 1637], [360, 1642]]},
 {'text': 'N KKT 00000000000001',
  'confidence': 0.9112566113471985,
  'bbox': [[361, 1693], [786, 1675], [788, 1727], [363, 1745]]},
 {'text': 'PH KKT 0000000000000001',
  'confidence': 0.8315380811691284,
  'bbox': [[351, 1908], [833, 1887], [835, 1942], [353, 1963]]}]


class DiscountTotalTests(unittest.TestCase):
    def setUp(self):
        self.blocks = copy.deepcopy(BLOCKS)

    def replace(self, old, new, occurrence=0):
        matches = [b for b in self.blocks if b['text'] == old]
        matches[occurrence]['text'] = new

    def result(self):
        rows = parser.group_into_rows(self.blocks)
        return parser.parse_structured_items(rows), parser.find_total(rows)[0]

    def reject(self):
        self.assertIsNone(parser._recover_discount_total(self.blocks))
        items, total = self.result()
        self.assertNotEqual(total, 136.99)
        self.assertFalse(any('price_before_discount' in item for item in items))

    def test_magnit_2_original(self):
        items, total = self.result()
        self.assertEqual(total, 129.99)
        self.assertEqual(len(items), 1)
        self.assertEqual(items[0], {'name': 'BURN НАПИТОК ЭНЕРГЕТИЧЕСКИЙ ОРИГИНАЛЬНЫЙ 0,449Л Ж/Б',
            'name_raw': '2947 БURN НАП ЗНеРГЕТ ОРИГИНАЛЬНЫЙ С.449Л М6', 'quantity': 1.0,
            'price': 129.99, 'total': 129.99, 'price_before_discount': 136.99,
            'discount': 7.0, 'receipt_total_raw': 129.90, 'payment_raw': 125.99})

    def test_different_product_and_amount(self):
        self.replace('2947 БURN НАП ЗНеРГЕТ ОРИГИНАЛЬНЫЙ С.449Л М6', '1234 СОК ЯБЛОЧНЫЙ')
        for b in self.blocks:
            b['text'] = {'136.99':'105.00', '129.99':'100.00', '7.00':'5.00',
                         '129.90':'100.00', '125.99':'100.00'}.get(b['text'], b['text'])
        items, total = self.result()
        self.assertEqual(total, 100.0)
        self.assertEqual(items[0]['name'], 'СОК ЯБЛОЧНЫЙ')
        self.assertEqual(items[0]['discount'], 5.0)
        self.assertNotIn('payment_raw', items[0])

    def test_payment_conflict(self):
        self.replace('125.99', '115.99')
        self.reject()

    def test_net_conflict(self):
        self.replace('129.90', '119.90')
        self.reject()

    def test_discount_conflict(self):
        self.replace('7.00', '8.00', 1)
        self.reject()

    def test_card_discount_conflict(self):
        self.replace('7.00', '8.00')
        self.reject()

    def test_wrong_quantity(self):
        self.replace('1LT.', '2LT.')
        self.reject()

    def test_missing_quantity(self):
        self.blocks = [b for b in self.blocks if b['text'] != '1LT.']
        self.reject()

    def test_wrong_quantity_geometry(self):
        b = next(b for b in self.blocks if b['text']=='1LT.')
        b['bbox'] = [[x,y+200] for x,y in b['bbox']]
        self.reject()

    def test_mixed_payment(self):
        b = copy.deepcopy(next(b for b in self.blocks if b['text']=='БЕЗНАЛИЧНЫМИ'))
        b['text']='НАЛИЧНЫМИ'
        b['bbox']=[[x,y+80] for x,y in b['bbox']]
        self.blocks.append(b)
        self.reject()

    def test_missing_fiscal_context(self):
        self.blocks=[b for b in self.blocks if b['text']!='ПPИХOД']
        self.reject()

    def test_extra_price(self):
        b=copy.deepcopy(next(b for b in self.blocks if b['text']=='7.00'))
        b['text']='20.00'
        b['bbox']=[[x,y-100] for x,y in b['bbox']]
        self.blocks.append(b)
        self.reject()

    def test_gross_is_not_total(self):
        rows = [[{'text': 'МТОГ 6Е3 СКИДОК'}, {'text':'136.99'}],
                [{'text': 'ИТОГ'}, {'text':'129.99'}]]
        self.assertEqual(parser.find_total(rows)[0],129.99)
        self.assertIsNone(parser.find_total(rows[:1])[0])

    def test_independent_audit_reference(self):
        # Самосогласованный, но неверный итог не должен получить OK.
        fake = SimpleNamespace(group_into_rows=lambda b: [], detect_receipt_type=lambda r:'products',
            parse_structured_items=lambda r: [{'name':'Чек','quantity':1,'price':136.99,'total':136.99}],
            find_total=lambda r:(136.99,'ИТОГ'))
        baseline = {'slug':'025_Magnit_2','items_sum':136.99,'items_count':1,'sum_matches':True}
        with tempfile.TemporaryDirectory() as root:
            folder=Path(root)/baseline['slug']; folder.mkdir()
            (folder/'blocks.json').write_text('[]')
            (folder/'items.json').write_text(json.dumps(fake.parse_structured_items([])))
            result=run_receipt(Path(root),baseline,fake)
        self.assertEqual(result['status'],'mismatch',result)
        self.assertFalse(result['verified_total_matches'])


if __name__ == '__main__':
    unittest.main()
