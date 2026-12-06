# Реальные OCR-блоки без персональных и фискальных реквизитов.
import copy
import unittest
from extract_items import group_into_rows, parse_structured_items, find_total, detect_receipt_type, parse_product_row

PHONE_13 = [{'text': 'КАССОВЫЙ ЧЕК ПРИХОД',
  'confidence': 0.8562267422676086,
  'bbox': [[621, 809], [1029, 820], [1028, 888], [619, 877]]},
 {'text': '4EK: 0.000.000',
  'confidence': 0.9211364388465881,
  'bbox': [[166, 854], [563, 862], [562, 920], [165, 912]]},
 {'text': 'НАИМЕНОВАНИЕ',
  'confidence': 0.9335282444953918,
  'bbox': [[148, 956], [495, 967], [493, 1022], [146, 1011]]},
 {'text': 'HDC',
  'confidence': 0.745934009552002,
  'bbox': [[932, 978], [1032, 978], [1032, 1051], [932, 1051]]},
 {'text': 'КОЛ-ВО',
  'confidence': 0.7751476764678955,
  'bbox': [[1156, 977], [1343, 974], [1344, 1039], [1157, 1042]]},
 {'text': 'I',
  'confidence': 0.22365255653858185,
  'bbox': [[1482, 975], [1523, 977], [1520, 1040], [1479, 1038]]},
 {'text': 'EHA',
  'confidence': 0.9667819142341614,
  'bbox': [[142, 1004], [239, 1010], [236, 1073], [138, 1067]]},
 {'text': 'СТОИМОСТЬ',
  'confidence': 0.9806540012359619,
  'bbox': [[348, 1014], [613, 1024], [611, 1084], [346, 1074]]},
 {'text': 'ЭНЕРГЕТИЧЕСКИЙ НАПИТОК ТОРН НДС22%',
  'confidence': 0.8595982789993286,
  'bbox': [[135, 1059], [1115, 1086], [1113, 1157], [133, 1130]]},
 {'text': '1.00ОШТ. X',
  'confidence': 0.8710377812385559,
  'bbox': [[1164, 1088], [1461, 1088], [1461, 1151], [1164, 1151]]},
 {'text': '89.99',
  'confidence': 0.8991756439208984,
  'bbox': [[162, 1117], [322, 1123], [319, 1186], [159, 1179]]},
 {'text': '£9.99',
  'confidence': 0.9085251688957214,
  'bbox': [[459, 1127], [614, 1135], [611, 1197], [456, 1189]]},
 {'text': '[1+]0000',
  'confidence': 0.9326026439666748,
  'bbox': [[132, 1171], [410, 1177], [408, 1251], [131, 1246]]},
 {'text': 'ИТ0Г:..',
  'confidence': 0.5729334950447083,
  'bbox': [[123, 1285], [300, 1289], [299, 1343], [122, 1338]]},
 {'text': '..89.99',
  'confidence': 0.9710251092910767,
  'bbox': [[1336, 1308], [1493, 1311], [1492, 1362], [1334, 1358]]},
 {'text': 'ЕК ПЮЧАЯ НАЛОГИ: СУММА НДС',
  'confidence': 0.8872206211090088,
  'bbox': [[116, 1334], [705, 1344], [704, 1409], [115, 1398]]},
 {'text': '22',
  'confidence': 0.9977684617042542,
  'bbox': [[681, 1353], [771, 1353], [771, 1403], [681, 1403]]},
 {'text': '.16.23',
  'confidence': 0.9901172518730164,
  'bbox': [[1347, 1360], [1496, 1364], [1495, 1418], [1345, 1414]]},
 {'text': 'СГЛАТА: БЕЗНАЛИ- НЫМИ..',
  'confidence': 0.8780858516693115,
  'bbox': [[119, 1394], [604, 1403], [603, 1458], [118, 1449]]},
 {'text': '..89.99',
  'confidence': 0.9814754128456116,
  'bbox': [[1338, 1415], [1496, 1420], [1495, 1471], [1336, 1466]]}]

AUDIT_10 = [{'text': 'КАССОВЫЙ ЧЕК ПРИХОД',
  'confidence': 0.7303120493888855,
  'bbox': [[513, 935], [868, 938], [868, 985], [512, 982]]},
 {'text': 'K: 0.000.000',
  'confidence': 0.9229294657707214,
  'bbox': [[130, 986], [463, 980], [464, 1039], [131, 1045]]},
 {'text': 'АИМЕНОВАНИЕ',
  'confidence': 0.955244243144989,
  'bbox': [[136, 1082], [416, 1082], [416, 1134], [136, 1134]]},
 {'text': 'HDC',
  'confidence': 0.7434196472167969,
  'bbox': [[790, 1077], [880, 1077], [880, 1142], [790, 1142]]},
 {'text': 'КОЛ-BO',
  'confidence': 0.6222129464149475,
  'bbox': [[981, 1077], [1145, 1073], [1146, 1133], [982, 1137]]},
 {'text': 'U',
  'confidence': 0.1335718184709549,
  'bbox': [[1255, 1083], [1287, 1083], [1287, 1133], [1255, 1133]]},
 {'text': 'EHA',
  'confidence': 0.9273087978363037,
  'bbox': [[134, 1129], [215, 1129], [215, 1181], [134, 1181]]},
 {'text': 'СТОИМОСТЬ',
  'confidence': 0.929622232913971,
  'bbox': [[298, 1129], [513, 1129], [513, 1181], [298, 1181]]},
 {'text': 'АРТОФЕЛЬ КГ',
  'confidence': 0.8974624872207642,
  'bbox': [[134, 1172], [423, 1172], [423, 1231], [134, 1231]]},
 {'text': 'HDC10X 2.020KГ X',
  'confidence': 0.8529577255249023,
  'bbox': [[791, 1172], [1218, 1169], [1219, 1231], [792, 1234]]},
 {'text': '49.99',
  'confidence': 0.9389218091964722,
  'bbox': [[155, 1218], [281, 1220], [280, 1276], [154, 1274]]},
 {'text': '100.98',
  'confidence': 0.9991684556007385,
  'bbox': [[371, 1221], [518, 1221], [518, 1276], [371, 1276]]},
 {'text': 'ИTOF:..',
  'confidence': 0.5091651678085327,
  'bbox': [[135, 1263], [266, 1263], [266, 1313], [135, 1313]]},
 {'text': '100.98',
  'confidence': 0.9609896540641785,
  'bbox': [[1158, 1263], [1272, 1263], [1272, 1314], [1158, 1314]]},
 {'text': 'ЕКПЮЧАЯ НАЛОГИ: СУММА НДС 10Е...',
  'confidence': 0.8562111854553223,
  'bbox': [[131, 1309], [697, 1312], [697, 1359], [131, 1356]]},
 {'text': '..9.18',
  'confidence': 0.9201993942260742,
  'bbox': [[1157, 1311], [1271, 1311], [1271, 1359], [1157, 1359]]},
 {'text': 'ПАТЯ: БЕЗНАЛИЧНЫМИ....',
  'confidence': 0.8252939581871033,
  'bbox': [[128, 1355], [550, 1358], [550, 1406], [128, 1403]]},
 {'text': '..100.98',
  'confidence': 0.9339251518249512,
  'bbox': [[1121, 1356], [1269, 1356], [1269, 1403], [1121, 1403]]}]

class FiscalMarkerTests(unittest.TestCase):
    def parse(self, blocks):
        rows = group_into_rows(copy.deepcopy(blocks))
        return rows, parse_structured_items(rows), find_total(rows)[0]

    def test_phone_monetka_13(self):
        rows, items, total = self.parse(PHONE_13)
        self.assertEqual(detect_receipt_type(rows), 'products')
        self.assertEqual(len(items), 1)
        self.assertEqual(items[0]['name'], 'ЭНЕРГЕТИЧЕСКИЙ НАПИТОК ТОРН')
        self.assertEqual((items[0]['quantity'], items[0]['price'], items[0]['total'], total), (1, 89.99, 89.99, 89.99))
        self.assertTrue(items[0]['price_inferred'])
        self.assertEqual(items[0]['ocr_price_tokens'], ['89.99', '£9.99'])
        recovered = [b for r in rows for b in r if b.get('marker_recovered')]
        self.assertEqual(len(recovered), 1)
        self.assertEqual(recovered[0]['text_raw'], 'ИТ0Г:..')
        self.assertEqual(recovered[0]['confidence'], 0.5729334950447083)

    def test_audit_monetka_10(self):
        rows, items, total = self.parse(AUDIT_10)
        self.assertEqual(detect_receipt_type(rows), 'products')
        self.assertEqual(len(items), 1)
        self.assertEqual(items[0]['name'], 'КАРТОФЕЛЬ КГ')
        self.assertEqual((items[0]['quantity'], items[0]['price'], items[0]['total'], total), (2.02, 49.99, 100.98, 100.98))
        self.assertNotIn('price_inferred', items[0])

    def test_unconfirmed_payment(self):
        blocks = copy.deepcopy(PHONE_13)
        [b for b in blocks if b['text']=='..89.99'][-1]['text'] = '..79.99'
        rows, items, total = self.parse(blocks)
        self.assertFalse(any(b.get('marker_recovered') for r in rows for b in r))
        self.assertIsNone(total)
        self.assertFalse(any(i['total'] == 16.23 for i in items))

    def test_without_fiscal_header(self):
        rows, _, _ = self.parse([b for b in PHONE_13 if b['text'] != 'КАССОВЫЙ ЧЕК ПРИХОД'])
        self.assertFalse(any(b.get('marker_recovered') for r in rows for b in r))

    def test_tax_is_not_product(self):
        self.assertIsNone(parse_product_row('ЕК ПЮЧАЯ НАЛОГИ: СУММА НДС 22 .16.23'))

    def test_low_confidence_unrelated(self):
        blocks = copy.deepcopy(PHONE_13)
        b = copy.deepcopy(next(b for b in blocks if b['text']=='ИТ0Г:..'))
        b['text'] = 'ПОСТОРОННИЙ ТЕКСТ'
        blocks.append(b)
        rows, _, _ = self.parse(blocks)
        self.assertFalse(any(b['text']=='ПОСТОРОННИЙ ТЕКСТ' for r in rows for b in r))

if __name__ == '__main__':
    unittest.main()
