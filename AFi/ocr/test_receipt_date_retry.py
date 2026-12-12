import unittest
from copy import deepcopy
from datetime import date
from PIL import Image
from extract_items import group_into_rows, extract_receipt_datetime
from receipt_date_retry import find_damaged_date, retry_receipt_datetime, _crop


class DateRetryTests(unittest.TestCase):
    def setUp(self):
        texts = ['КАССОВЫЙ ЧЕК', 'ПРИХОД', 'ИТОГ 129.99', 'РН ККТ 0000000000000001', '08.13.26 23:14']
        self.rows = group_into_rows([{'text': t, 'confidence': .95, 'bbox': [[20,20+i*30],[220,20+i*30],[220,40+i*30],[20,40+i*30]]} for i,t in enumerate(texts)])
        self.image = Image.new('RGB',(600,400),'white')
        self.today = date(2026,12,13)

    def run_retry(self, *answers):
        calls = iter(answers)
        return retry_receipt_datetime(self.rows,self.image,(300,200),lambda im: next(calls),today=self.today)

    def answer(self, text='08.11.26 23:14', confidence=.95):
        return [{'text':text,'confidence':confidence}]

    def test_consensus(self):
        before = deepcopy(self.rows)
        value,info = self.run_retry(self.answer(),self.answer())
        self.assertEqual(value,'2026-11-08T23:14')
        self.assertEqual(info['status'],'accepted')
        self.assertEqual(self.rows,before)

    def test_conflict(self):
        self.assertIsNone(self.run_retry(self.answer(),self.answer('08.12.26 23:14'))[0])

    def test_low_confidence(self):
        self.assertIsNone(self.run_retry(self.answer(),self.answer(confidence=.79))[0])

    def test_invalid_calendar(self):
        self.assertIsNone(self.run_retry(self.answer('08.13.26 23:14'),self.answer())[0])

    def test_changed_time(self):
        a=self.answer('08.11.26 23:15')
        self.assertIsNone(self.run_retry(a,a)[0])

    def test_multiple_changed_digits(self):
        a=self.answer('09.11.26 23:14')
        self.assertIsNone(self.run_retry(a,a)[0])

    def test_valid_date_no_retry(self):
        self.rows[-1][0]['text']='08.11.26 23:14'
        self.assertEqual(self.run_retry()[1]['status'],'not_eligible')

    def test_missing_register(self):
        self.rows[-2][0]['text']='СРОК ГОДНОСТИ'
        self.assertIsNone(find_damaged_date(self.rows))

    def test_other_date(self):
        self.rows.insert(0,[{'text':'Дата изготовления 01.11.26'}])
        self.assertIsNone(find_damaged_date(self.rows))

    def test_error_isolated(self):
        self.assertEqual(self.run_retry()[1]['status'],'error')

    def test_crop_scaling(self):
        image=Image.new('RGB',(600,400),'black')
        image.paste('red',(40,40,440,80))
        crop=_crop(image,(300,200),[[20,20],[220,20],[220,40],[20,40]])
        self.assertEqual(crop.getpixel((crop.width//2,crop.height//2)),(255,0,0))

    def test_outside_crop(self):
        self.rows[-1][0]['bbox'][1][0]=301
        self.assertEqual(self.run_retry()[1]['status'],'error')

if __name__ == '__main__':
    unittest.main()
