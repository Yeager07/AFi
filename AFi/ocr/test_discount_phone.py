import copy
import unittest
import extract_items as parser

# Реальные координаты и уверенность OCR; фискальные номера обезличены.
BLOCKS = [{'text': 'EHA', 'confidence': 0.9200780987739563, 'bbox': [[355, 738], [447, 741], [446, 789], [353, 786]]},
 {'text': 'KOL-80',
  'confidence': 0.6700267195701599,
  'bbox': [[830, 736], [954, 732], [956, 780], [831, 784]]},
 {'text': 'ИТОГ',
  'confidence': 0.7022759318351746,
  'bbox': [[1133, 729], [1218, 726], [1220, 776], [1134, 779]]},
 {'text': 'ЦЕНА СО СКИДКОЙ',
  'confidence': 0.8623540997505188,
  'bbox': [[487, 742], [786, 735], [787, 787], [488, 794]]},
 {'text': '2947 БURМ Н8П ЗНЕРГЕТ ОРИГИНАЛЬНЫЙ П.449Л М6',
  'confidence': 0.6340525150299072,
  'bbox': [[350, 784], [1226, 770], [1227, 831], [351, 846]]},
 {'text': '1OT.',
  'confidence': 0.5217567086219788,
  'bbox': [[930, 826], [1012, 826], [1012, 877], [930, 877]]},
 {'text': '129.99',
  'confidence': 0.9353001713752747,
  'bbox': [[1102, 824], [1226, 820], [1228, 871], [1103, 875]]},
 {'text': '136.99',
  'confidence': 0.9969078898429871,
  'bbox': [[356, 837], [482, 837], [482, 889], [356, 889]]},
 {'text': '129.99',
  'confidence': 0.9791800379753113,
  'bbox': [[624, 835], [749, 830], [751, 882], [626, 887]]},
 {'text': '.0.0',
  'confidence': 0.9634473919868469,
  'bbox': [[1138, 934], [1234, 934], [1234, 984], [1138, 984]]},
 {'text': 'баланс бонусов',
  'confidence': 0.5982247591018677,
  'bbox': [[356, 958], [636, 953], [637, 997], [357, 1002]]},
 {'text': '7.00',
  'confidence': 0.9760386347770691,
  'bbox': [[1147, 995], [1239, 995], [1239, 1048], [1147, 1048]]},
 {'text': 'Скидка по Карте Магнит',
  'confidence': 0.7747130990028381,
  'bbox': [[355, 1019], [788, 1011], [789, 1059], [356, 1067]]},
 {'text': '136.99',
  'confidence': 0.9438624382019043,
  'bbox': [[1112, 1045], [1238, 1041], [1240, 1093], [1113, 1097]]},
 {'text': 'МТОГ 6Е3 СКИДОК',
  'confidence': 0.7844974398612976,
  'bbox': [[354, 1068], [658, 1062], [659, 1112], [355, 1117]]},
 {'text': '7.00',
  'confidence': 0.9799376130104065,
  'bbox': [[1056, 1096], [1220, 1092], [1221, 1143], [1057, 1146]]},
 {'text': 'CKИДKA',
  'confidence': 0.46263745427131653,
  'bbox': [[353, 1118], [597, 1115], [598, 1161], [354, 1164]]},
 {'text': '129.90',
  'confidence': 0.9368593096733093,
  'bbox': [[982, 1148], [1219, 1140], [1221, 1189], [983, 1197]]},
 {'text': 'MTOF',
  'confidence': 0.5919346809387207,
  'bbox': [[351, 1164], [528, 1161], [529, 1210], [352, 1213]]},
 {'text': 'БЕЗНАЛИЧЫМИ',
  'confidence': 0.6667340993881226,
  'bbox': [[353, 1212], [603, 1208], [604, 1259], [354, 1263]]},
 {'text': '129.99',
  'confidence': 0.924767792224884,
  'bbox': [[710, 1203], [836, 1198], [838, 1253], [713, 1259]]},
 {'text': 'ПPИХОД',
  'confidence': 0.5448346734046936,
  'bbox': [[358, 1587], [485, 1582], [487, 1637], [360, 1642]]},
 {'text': 'N KKT 11111111111111',
  'confidence': 0.9249367713928223,
  'bbox': [[361, 1693], [786, 1675], [788, 1727], [363, 1745]]},
 {'text': 'PH KKT 1111111111111111',
  'confidence': 0.8184956312179565,
  'bbox': [[352, 1908], [832, 1887], [834, 1942], [354, 1963]]}]

class DiscountPhoneTests(unittest.TestCase):
    def setUp(self):
        self.blocks = copy.deepcopy(BLOCKS)

    def block(self, text):
        return next(b for b in self.blocks if b['text'] == text)

    def reject(self):
        self.assertIsNone(parser._recover_discount_total(self.blocks))

    def test_phone(self):
        rows = parser.group_into_rows(self.blocks)
        self.assertEqual(parser.find_total(rows)[0], 129.99)
        self.assertEqual(parser.parse_structured_items(rows), [dict(
            name='BURN НАПИТОК ЭНЕРГЕТИЧЕСКИЙ ОРИГИНАЛЬНЫЙ 0,449Л Ж/Б',
            name_raw='2947 БURМ Н8П ЗНЕРГЕТ ОРИГИНАЛЬНЫЙ П.449Л М6',
            quantity=1.0, price=129.99, total=129.99, price_before_discount=136.99,
            discount=7.0, receipt_total_raw=129.90)])

    def test_weak_total_below_local_threshold(self):
        self.block('MTOF')['confidence'] = .54
        self.reject()

    def test_moved_total(self):
        b = self.block('MTOF')
        b['bbox'] = [[x,y+90] for x,y in b['bbox']]
        self.reject()

    def test_moved_quantity(self):
        b = self.block('1OT.')
        b['bbox'] = [[x,y+150] for x,y in b['bbox']]
        self.reject()

    def test_conflicting_payment(self):
        b = max((b for b in self.blocks if b['text']=='129.99'), key=lambda b: b['bbox'][0][1])
        b['text']='119.90'
        self.reject()

    def test_duplicate_payment(self):
        b = copy.deepcopy(self.block('БЕЗНАЛИЧЫМИ'))
        b['text']='БЕЗНАЛИЧНЫМИ'
        self.blocks.append(b)
        self.reject()

    def test_missing_arrival(self):
        self.blocks.remove(self.block('ПPИХОД'))
        self.reject()

if __name__ == '__main__':
    unittest.main()
