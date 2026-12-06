# ============================================================
# Регрессия v3.10: объединённые строки Monetka_7.
# OCR-блоки товарной зоны из исходного аудита.
# ============================================================
import copy
import unittest
from extract_items import group_into_rows, parse_structured_items, find_total, split_merged_product_rows, _split_product_row

BLOCKS = [{'text': 'НАИМЕНОВАНИЕ',
  'confidence': 0.8517321944236755,
  'bbox': [[351, 760], [432, 765], [431, 783], [350, 778]]},
 {'text': 'HAC',
  'confidence': 0.7725052833557129,
  'bbox': [[522, 768], [548, 768], [548, 788], [522, 788]]},
 {'text': 'КОЛ-ВО',
  'confidence': 0.6535741686820984,
  'bbox': [[572, 767], [617, 765], [618, 784], [573, 787]]},
 {'text': 'ЦЕHA',
  'confidence': 0.695645809173584,
  'bbox': [[643, 766], [675, 766], [675, 785], [643, 785]]},
 {'text': 'СТОИМОСТЬ',
  'confidence': 0.9571417570114136,
  'bbox': [[693, 768], [755, 767], [756, 785], [693, 786]]},
 {'text': 'РИС КРУГЛОЗЕРНИ УВЕЛКА К/ НДС103',
  'confidence': 0.8629665374755859,
  'bbox': [[350, 776], [567, 785], [566, 805], [349, 796]]},
 {'text': 'КРУПА ГРЕЧНЕВАЯ ЯДРИЦА УВЕ НДС10Ъ',
  'confidence': 0.9215325713157654,
  'bbox': [[350, 791], [567, 801], [566, 822], [349, 812]]},
 {'text': '1.000ШТ.X',
  'confidence': 0.8260700106620789,
  'bbox': [[573, 784], [643, 780], [644, 798], [574, 802]]},
 {'text': '1.000ШТ. X',
  'confidence': 0.7637995481491089,
  'bbox': [[573, 801], [642, 796], [644, 814], [575, 819]]},
 {'text': '89.99',
  'confidence': 0.9972009658813477,
  'bbox': [[655, 783], [693, 783], [693, 801], [655, 801]]},
 {'text': '69.99',
  'confidence': 0.9964079856872559,
  'bbox': [[656, 799], [693, 799], [693, 817], [656, 817]]},
 {'text': '89.99',
  'confidence': 0.9978199005126953,
  'bbox': [[719, 784], [756, 784], [756, 802], [719, 802]]},
 {'text': '69.99',
  'confidence': 0.998714804649353,
  'bbox': [[719, 800], [756, 800], [756, 818], [719, 818]]},
 {'text': 'МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА В НДС10',
  'confidence': 0.9387211799621582,
  'bbox': [[350, 808], [567, 817], [566, 837], [349, 828]]},
 {'text': 'БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10',
  'confidence': 0.932505190372467,
  'bbox': [[350, 824], [567, 833], [566, 853], [349, 844]]},
 {'text': '1.000ШТ.X',
  'confidence': 0.8026232123374939,
  'bbox': [[573, 817], [643, 813], [644, 831], [574, 835]]},
 {'text': '1.000UT.X',
  'confidence': 0.817733883857727,
  'bbox': [[573, 833], [642, 829], [643, 847], [574, 851]]},
 {'text': '74.99',
  'confidence': 0.9953913688659668,
  'bbox': [[655, 828], [693, 831], [692, 850], [654, 847]]},
 {'text': '69.99',
  'confidence': 0.9250219464302063,
  'bbox': [[656, 813], [693, 816], [692, 835], [655, 832]]},
 {'text': '74.99',
  'confidence': 0.9979874491691589,
  'bbox': [[719, 831], [756, 831], [756, 849], [719, 849]]},
 {'text': '69.99',
  'confidence': 0.9964507818222046,
  'bbox': [[720, 817], [755, 817], [755, 832], [720, 832]]},
 {'text': 'ЯИЦО КУРИНОЕ С1/СО УПАК. 1 НДС10',
  'confidence': 0.9324919581413269,
  'bbox': [[350, 840], [567, 849], [566, 869], [349, 860]]},
 {'text': '1.000ШТ. X',
  'confidence': 0.7998746037483215,
  'bbox': [[572, 850], [641, 845], [643, 863], [574, 868]]},
 {'text': '119.99',
  'confidence': 0.9983005523681641,
  'bbox': [[650, 846], [692, 846], [692, 864], [650, 864]]},
 {'text': '119.99',
  'confidence': 0.9952401518821716,
  'bbox': [[714, 849], [755, 849], [755, 864], [714, 864]]},
 {'text': 'КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫИ НДС10',
  'confidence': 0.8827706575393677,
  'bbox': [[350, 855], [567, 866], [566, 887], [349, 876]]},
 {'text': 'ЯБЛОКО ГОЛДЕН, КГ',
  'confidence': 0.9611081480979919,
  'bbox': [[351, 872], [464, 879], [463, 897], [350, 890]]},
 {'text': 'HAC10%',
  'confidence': 0.9185670018196106,
  'bbox': [[522, 882], [566, 882], [566, 900], [522, 900]]},
 {'text': '1.000UT.X',
  'confidence': 0.7894262671470642,
  'bbox': [[572, 866], [643, 862], [644, 880], [573, 884]]},
 {'text': '0.958KG X',
  'confidence': 0.8608850836753845,
  'bbox': [[572, 881], [637, 878], [637, 896], [572, 899]]},
 {'text': '159.99',
  'confidence': 0.9973127841949463,
  'bbox': [[649, 862], [693, 862], [693, 881], [649, 881]]},
 {'text': '149.99',
  'confidence': 0.9975504279136658,
  'bbox': [[650, 880], [692, 880], [692, 895], [650, 895]]},
 {'text': '159.99',
  'confidence': 0.9986721873283386,
  'bbox': [[714, 863], [756, 863], [756, 882], [714, 882]]},
 {'text': '143.69',
  'confidence': 0.9982350468635559,
  'bbox': [[715, 881], [755, 881], [755, 896], [715, 896]]},
 {'text': 'ФАРИ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10Е',
  'confidence': 0.8952659964561462,
  'bbox': [[350, 888], [567, 898], [566, 918], [349, 908]]},
 {'text': '1.000ШТ.X',
  'confidence': 0.7981472015380859,
  'bbox': [[573, 897], [642, 894], [642, 912], [573, 915]]},
 {'text': '199.99',
  'confidence': 0.9982786178588867,
  'bbox': [[650, 896], [691, 896], [691, 911], [650, 911]]},
 {'text': '199.99',
  'confidence': 0.9965600967407227,
  'bbox': [[714, 897], [755, 897], [755, 912], [714, 912]]},
 {'text': 'СМЕСЬ МАГГИ НА ВТОРОЕ НЕЖН НДС22%',
  'confidence': 0.9399166107177734,
  'bbox': [[350, 906], [567, 915], [566, 935], [349, 926]]},
 {'text': 'ИТОГ:.',
  'confidence': 0.8555272221565247,
  'bbox': [[351, 922], [395, 926], [393, 944], [349, 940]]},
 {'text': '1.000ШТ.X',
  'confidence': 0.8541117906570435,
  'bbox': [[572, 915], [642, 912], [642, 930], [572, 933]]},
 {'text': '84.99',
  'confidence': 0.9985209703445435,
  'bbox': [[654, 912], [692, 912], [692, 930], [654, 930]]},
 {'text': '1013.61',
  'confidence': 0.9983232617378235,
  'bbox': [[705, 929], [755, 929], [755, 947], [705, 947]]},
 {'text': '84.99',
  'confidence': 0.9984865188598633,
  'bbox': [[718, 913], [756, 913], [756, 931], [718, 931]]}]


class MergedRowsTests(unittest.TestCase):
    def test_receipt(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        items = parse_structured_items(rows)
        self.assertEqual(len(items), 9)
        self.assertEqual([i['total'] for i in items], [89.99,69.99,69.99,74.99,119.99,159.99,143.69,199.99,84.99])
        self.assertEqual(items[6]['quantity'], 0.958)
        self.assertEqual(items[6]['price'], 149.99)
        self.assertEqual(find_total(rows)[0], 1013.61)
        self.assertAlmostEqual(sum(i['quantity']*i['price'] for i in items), 1013.61, places=2)

    def test_two_items(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        self.assertEqual(len(rows), 11)
        self.assertIn('РИС', rows[1][0]['text'])
        self.assertIn('КРУПА', rows[2][0]['text'])

    def test_total_separated(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        self.assertIn('СМЕСЬ', rows[-2][0]['text'])
        self.assertIn('ИТОГ', rows[-1][0]['text'])

    def test_missing_coordinates(self):
        row = [{'text':'1.000ШТ. X'}, {'text':'1.000ШТ. X'}]
        self.assertEqual(_split_product_row(row), [row])

    def test_ambiguous_geometry(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        row = rows[1] + rows[2]
        row = copy.deepcopy(row)
        row[0]['y_center'] = (row[1]['y_center'] + row[len(rows[1])+1]['y_center']) / 2
        self.assertEqual(_split_product_row(row), [row])

    def test_inconsistent_price(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        row = copy.deepcopy(rows[1] + rows[2])
        row[3]['text'] = '90.99'
        self.assertEqual(_split_product_row(row), [row])

    def test_no_header(self):
        rows = group_into_rows(copy.deepcopy(BLOCKS))
        row = rows[1] + rows[2]
        self.assertEqual(split_merged_product_rows([row]), [row])

if __name__ == '__main__':
    unittest.main()
