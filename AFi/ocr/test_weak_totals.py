# Реальные координаты OCR; нерелевантные реквизиты исключены, номера ККТ заменены нулями.
import copy
import unittest
from extract_items import group_into_rows, find_total, parse_structured_items, detect_receipt_type, _repair_weak_total_blocks

BILET_3 = [{'bbox': [[374, 663], [538, 663], [538, 713], [374, 713]],
  'confidence': 0.962245762348175,
  'text': '1.Билет'},
 {'bbox': [[692, 712], [862, 709], [863, 759], [693, 763]],
  'confidence': 0.9380971193313599,
  'text': '1 X 600.00'},
 {'bbox': [[1031, 710], [1288, 702], [1290, 753], [1033, 761]],
  'confidence': 0.8431602716445923,
  'text': '≡600.00 PYB'},
 {'bbox': [[376, 772], [542, 772], [542, 822], [376, 822]],
  'confidence': 0.9723171591758728,
  'text': '2.Билет'},
 {'bbox': [[695, 822], [864, 817], [865, 867], [696, 872]],
  'confidence': 0.9588295817375183,
  'text': '1 X 600.00'},
 {'bbox': [[1032, 816], [1290, 808], [1292, 860], [1034, 868]],
  'confidence': 0.8172183036804199,
  'text': '600.00 PY6'},
 {'bbox': [[381, 878], [548, 882], [546, 932], [380, 928]],
  'confidence': 0.9746870398521423,
  'text': '3.Билет'},
 {'bbox': [[699, 928], [866, 924], [867, 974], [700, 978]],
  'confidence': 0.9512410163879395,
  'text': '1 X 600.00'},
 {'bbox': [[1033, 921], [1290, 915], [1291, 966], [1035, 972]],
  'confidence': 0.8355535268783569,
  'text': '600.00 PYB'},
 {'bbox': [[1013, 1213], [1295, 1208], [1296, 1301], [1014, 1306]],
  'confidence': 0.8554267287254333,
  'text': '1800.00 PYБ'},
 {'bbox': [[374, 1229], [477, 1229], [477, 1316], [374, 1316]],
  'confidence': 0.5858103632926941,
  'text': 'ИТОг'},
 {'bbox': [[1031, 1304], [1288, 1300], [1289, 1348], [1031, 1352]],
  'confidence': 0.852438747882843,
  'text': '≡1800.00 PYB'},
 {'bbox': [[383, 1319], [1003, 1302], [1004, 1353], [384, 1370]],
  'confidence': 0.9736382365226746,
  'text': 'ПРЕДВАРИТЕЛЬНАЯ ОПЛАТА (АВАНС)'},
 {'bbox': [[1018, 1355], [1292, 1350], [1293, 1398], [1019, 1404]],
  'confidence': 0.820672333240509,
  'text': '≡1800.00 PYB'},
 {'bbox': [[1155, 1660], [1296, 1660], [1296, 1710], [1155, 1710]],
  'confidence': 0.9884479641914368,
  'text': 'ПРИХОД'},
 {'bbox': [[399, 1714], [930, 1705], [931, 1754], [400, 1762]],
  'confidence': 0.9879160523414612,
  'text': 'PH KKT: 0000000000000000'}]

BILET_4 = [{'bbox': [[1201, 354], [1343, 359], [1341, 418], [1199, 412]],
  'confidence': 0.915463924407959,
  'text': 'ПРИХОД'},
 {'bbox': [[446, 520], [557, 515], [560, 566], [449, 572]],
  'confidence': 0.6782814860343933,
  'text': 'Билет'},
 {'bbox': [[755, 555], [980, 553], [980, 602], [755, 604]],
  'confidence': 0.9549835920333862,
  'text': '1.000 X 400.00'},
 {'bbox': [[1097, 556], [1344, 553], [1345, 601], [1098, 604]],
  'confidence': 0.8180922269821167,
  'text': '400.00 PY6'},
 {'bbox': [[448, 612], [560, 609], [562, 657], [450, 661]],
  'confidence': 0.4761870801448822,
  'text': 'БИле:Т'},
 {'bbox': [[756, 647], [982, 645], [982, 693], [756, 695]],
  'confidence': 0.9691773653030396,
  'text': '1.000 X 400.00'},
 {'bbox': [[1096, 646], [1344, 644], [1345, 692], [1097, 694]],
  'confidence': 0.8618069291114807,
  'text': '≡400.00 PYB'},
 {'bbox': [[450, 701], [563, 701], [563, 748], [450, 748]],
  'confidence': 0.5615066289901733,
  'text': 'БИЛЕ:Т'},
 {'bbox': [[756, 740], [982, 738], [982, 783], [756, 785]],
  'confidence': 0.9764770865440369,
  'text': '1.000 X 400.00'},
 {'bbox': [[1097, 738], [1345, 732], [1346, 781], [1098, 787]],
  'confidence': 0.8038721680641174,
  'text': '≡400.00 PY6'},
 {'bbox': [[452, 791], [564, 791], [564, 838], [452, 838]],
  'confidence': 0.6920655369758606,
  'text': 'Билет'},
 {'bbox': [[760, 830], [984, 826], [984, 874], [760, 878]],
  'confidence': 0.9421859979629517,
  'text': '1.000 X 400.00'},
 {'bbox': [[1098, 828], [1347, 821], [1348, 869], [1099, 876]],
  'confidence': 0.835524320602417,
  'text': '≡400.00 PY6'},
 {'bbox': [[1076, 1100], [1351, 1100], [1351, 1193], [1076, 1193]],
  'confidence': 0.8645777106285095,
  'text': '1600.00 PYE'},
 {'bbox': [[459, 1118], [548, 1118], [548, 1198], [459, 1198]],
  'confidence': 0.5713425278663635,
  'text': 'ИТОГ'},
 {'bbox': [[461, 1202], [1066, 1191], [1067, 1241], [461, 1252]],
  'confidence': 0.9467952847480774,
  'text': 'ПРЕДВАРИТЕПЬНАЯ ОППАТА (АВАНС)'},
 {'bbox': [[1094, 1193], [1341, 1189], [1342, 1235], [1095, 1239]],
  'confidence': 0.889362633228302,
  'text': '≡1600.00 PYb'},
 {'bbox': [[475, 1546], [984, 1549], [984, 1594], [475, 1591]],
  'confidence': 0.9621650576591492,
  'text': 'PH KKT: 0000000000000000'}]

MAGNIT_1 = [{'bbox': [[518, 685], [1119, 711], [1116, 776], [515, 750]],
  'confidence': 0.8286014795303345,
  'text': 'ЦЕНА СО СКИДКОЙ КОЛ-ВО'},
 {'bbox': [[1347, 706], [1466, 703], [1467, 773], [1349, 776]],
  'confidence': 0.6799842119216919,
  'text': 'ИТОГ'},
 {'bbox': [[335, 742], [1471, 764], [1470, 848], [333, 826]],
  'confidence': 0.7344300746917725,
  'text': 'МИRЕ! ТОРТ ПЛОМБИРНЫЙ 0,75КГ КОРРЕКССХЛЕБПРОМ'},
 {'bbox': [[345, 812], [508, 816], [506, 882], [343, 878]],
  'confidence': 0.9786889553070068,
  'text': '729.90'},
 {'bbox': [[697, 821], [857, 826], [854, 895], [695, 890]],
  'confidence': 0.9417595863342285,
  'text': '729.99'},
 {'bbox': [[1080, 834], [1189, 834], [1189, 901], [1080, 901]],
  'confidence': 0.8781924247741699,
  'text': '1WT.'},
 {'bbox': [[1296, 830], [1463, 819], [1467, 888], [1300, 899]],
  'confidence': 0.9838104248046875,
  'text': '729.99'},
 {'bbox': [[348, 895], [526, 901], [524, 966], [346, 960]], 'confidence': 0.5510892868041992, 'text': 'ИТО'},
 {'bbox': [[1129, 921], [1430, 902], [1434, 969], [1133, 988]],
  'confidence': 0.989393413066864,
  'text': '729.99'},
 {'bbox': [[348, 959], [657, 969], [655, 1031], [346, 1021]],
  'confidence': 0.7030551433563232,
  'text': 'БЕЗНАЛИНЫМИ'},
 {'bbox': [[791, 971], [951, 977], [949, 1039], [789, 1033]],
  'confidence': 0.8809410929679871,
  'text': '729.99'},
 {'bbox': [[354, 1415], [513, 1411], [515, 1476], [356, 1480]],
  'confidence': 0.8992236256599426,
  'text': 'ПРИХОД'},
 {'bbox': [[358, 1540], [878, 1522], [881, 1586], [360, 1604]],
  'confidence': 0.9541723132133484,
  'text': '0H KKT 00000000000000'},
 {'bbox': [[365, 1778], [928, 1757], [931, 1845], [368, 1866]],
  'confidence': 0.9137678742408752,
  'text': 'PH KKT 0000000000000000'}]

class WeakTotalTests(unittest.TestCase):
    def check_receipt(self, blocks, kind, quantity, price, total):
        rows = group_into_rows(copy.deepcopy(blocks))
        self.assertEqual(detect_receipt_type(rows), kind)
        self.assertEqual(find_total(rows)[0], total)
        items = parse_structured_items(rows)
        self.assertEqual(len(items), 1)
        self.assertEqual((items[0]['quantity'], items[0]['price'], items[0]['total']), (quantity, price, total))
        self.assertEqual(sum(bool(b.get('marker_recovered')) for row in rows for b in row), 1)

    def test_bilet_3(self):
        self.check_receipt(BILET_3, 'tickets', 3, 600, 1800)

    def test_bilet_4(self):
        self.check_receipt(BILET_4, 'tickets', 4, 400, 1600)

    def test_magnit_1(self):
        self.check_receipt(MAGNIT_1, 'products', 1, 729.99, 729.99)

    def test_payment_mismatch(self):
        blocks = copy.deepcopy(BILET_3)
        next(b for b in blocks if b['text'].startswith('≡1800'))['text'] = '≡1801.00 PYB'
        self.assertEqual(_repair_weak_total_blocks(blocks), blocks)

    def test_missing_fiscal_context(self):
        blocks = [b for b in MAGNIT_1 if b['text'] != 'ПРИХОД']
        self.assertEqual(_repair_weak_total_blocks(blocks), blocks)

    def test_bad_geometry(self):
        blocks = copy.deepcopy(MAGNIT_1)
        marker = next(b for b in blocks if b['text'] == 'ИТО')
        marker['bbox'] = [[x, y-300] for x,y in marker['bbox']]
        self.assertEqual(_repair_weak_total_blocks(blocks), blocks)

    def test_ticket_sum_mismatch(self):
        blocks = copy.deepcopy(BILET_3)
        next(b for b in blocks if b['text'] == '1 X 600.00')['text'] = '1 X 601.00'
        self.assertEqual(_repair_weak_total_blocks(blocks), blocks)

    def test_low_confidence(self):
        blocks = copy.deepcopy(MAGNIT_1)
        next(b for b in blocks if b['text'] == 'ИТО')['confidence'] = 0.49
        self.assertEqual(_repair_weak_total_blocks(blocks), blocks)

if __name__ == '__main__':
    unittest.main()
