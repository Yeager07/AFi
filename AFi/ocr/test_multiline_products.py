import copy
import unittest
from extract_items import group_into_rows, parse_structured_items, find_total

# Реальные OCR-блоки товарной зоны Monetka_13; реквизиты исключены.
BLOCKS = [{'text': 'КАССОВЫЙ ЧЕК ПРИХОД',
  'confidence': 0.9054398536682129,
  'bbox': [[623, 810], [1026, 822], [1025, 885], [621, 873]]},
 {'text': '4EK: 0.000.000', 'confidence': 0.9374377131462097, 'bbox': [[165, 853], [563, 862], [562, 921], [163, 912]]},
 {'text': 'НАИМЕНОВАНИЕ', 'confidence': 0.9483094215393066, 'bbox': [[148, 956], [496, 967], [494, 1022], [146, 1011]]},
 {'text': 'HDC', 'confidence': 0.7512734532356262, 'bbox': [[931, 977], [1032, 977], [1032, 1050], [931, 1050]]},
 {'text': 'КОЛ-ВО', 'confidence': 0.7569342255592346, 'bbox': [[1156, 977], [1343, 974], [1344, 1039], [1157, 1042]]},
 {'text': 'I', 'confidence': 0.22180292010307312, 'bbox': [[1481, 978], [1520, 978], [1520, 1039], [1481, 1039]]},
 {'text': 'EHA', 'confidence': 0.9808219075202942, 'bbox': [[140, 1006], [238, 1009], [236, 1071], [139, 1068]]},
 {'text': 'СТОИМОСТЬ', 'confidence': 0.9819728136062622, 'bbox': [[347, 1014], [613, 1024], [611, 1084], [345, 1074]]},
 {'text': 'ЭНЕРГЕТИЧЕСКИЙ НАПИТОК ТОРН НДС22%',
  'confidence': 0.8685336112976074,
  'bbox': [[136, 1059], [1114, 1087], [1112, 1155], [134, 1127]]},
 {'text': '1.00ОШТ. X',
  'confidence': 0.8515312075614929,
  'bbox': [[1164, 1088], [1462, 1088], [1462, 1151], [1164, 1151]]},
 {'text': '39.99', 'confidence': 0.9319394826889038, 'bbox': [[162, 1117], [322, 1123], [319, 1186], [159, 1179]]},
 {'text': '£9.99', 'confidence': 0.8974441289901733, 'bbox': [[459, 1127], [615, 1134], [612, 1197], [456, 1190]]},
 {'text': '[M1+]0000', 'confidence': 0.8970664143562317, 'bbox': [[132, 1171], [410, 1177], [408, 1251], [131, 1246]]},
 {'text': 'ИТОГ:...', 'confidence': 0.6118301153182983, 'bbox': [[125, 1287], [311, 1290], [310, 1340], [124, 1337]]},
 {'text': '.89.99', 'confidence': 0.990008533000946, 'bbox': [[1340, 1311], [1494, 1311], [1494, 1360], [1340, 1360]]},
 {'text': 'ЕКПЮЧАЯ НАЛОГИ: СУММА НДС 226.',
  'confidence': 0.8902103304862976,
  'bbox': [[120, 1338], [775, 1349], [774, 1408], [119, 1396]]},
 {'text': '.16.23', 'confidence': 0.9923326373100281, 'bbox': [[1347, 1363], [1494, 1363], [1494, 1414], [1347, 1414]]},
 {'text': 'СГЛАТА: БЕЗНАЛИ- НЫМИ..',
  'confidence': 0.8942385315895081,
  'bbox': [[121, 1396], [607, 1405], [606, 1457], [120, 1448]]},
 {'text': '..89.99',
  'confidence': 0.9887944459915161,
  'bbox': [[1335, 1415], [1495, 1420], [1494, 1470], [1333, 1465]]}]

class MultilineProductTests(unittest.TestCase):
    def parse(self, replacements=None):
        blocks = copy.deepcopy(BLOCKS)
        for b in blocks:
            if replacements and b['text'] in replacements:
                b['text'] = replacements[b['text']]
        rows = group_into_rows(blocks)
        return parse_structured_items(rows), find_total(rows)[0]

    def test_real_monetka_13(self):
        items, total = self.parse()
        self.assertEqual(len(items), 1)
        self.assertTrue(items[0]['name'].startswith('ЭНЕРГЕТИЧЕСКИЙ НАПИТОК'))
        self.assertEqual((items[0]['quantity'], items[0]['price'], items[0]['total'], total), (1, 89.99, 89.99, 89.99))
        self.assertTrue(items[0]['price_inferred'])
        self.assertEqual(items[0]['ocr_price_tokens'], ['39.99', '£9.99'])

    def test_clean_prices(self):
        items, total = self.parse({'39.99': '89.99', '£9.99': '89.99'})
        self.assertEqual(len(items), 1)
        self.assertTrue(items[0]['name'].startswith('ЭНЕРГЕТИЧЕСКИЙ НАПИТОК'))
        self.assertEqual(items[0]['total'], total)
        self.assertNotIn('price_inferred', items[0])

    def test_payment_mismatch(self):
        items, _ = self.parse({'..89.99': '..79.99'})
        self.assertEqual(items[0]['name'], 'Чек')
        self.assertNotIn('price_inferred', items[0])

    def test_other_quantity(self):
        items, _ = self.parse({'1.00ОШТ. X': '2.000ШТ. X'})
        self.assertEqual(items[0]['name'], 'Чек')

    def test_conflicting_clean_prices(self):
        items, _ = self.parse({'£9.99': '89.99'})
        self.assertEqual(items[0]['name'], 'Чек')

if __name__ == '__main__':
    unittest.main()
