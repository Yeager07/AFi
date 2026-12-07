"""Валидация входных OCR-блоков и сохранение корректных данных."""
import copy
import unittest
from extract_items import group_into_rows, detect_receipt_type, parse_structured_items, find_total


def block(text='ИТОГ 100.00', confidence=0.99, bbox=None):
    return {'text': text, 'confidence': confidence,
            'bbox': [[10, 10], [200, 10], [200, 30], [10, 30]] if bbox is None else bbox}


class InputValidationTests(unittest.TestCase):
    def test_empty_input(self):
        for value in (None, [], (), {}, 42, 'text', True):
            with self.subTest(value=value):
                rows = group_into_rows(value)
                self.assertEqual(rows, [])
                self.assertEqual(detect_receipt_type(rows), 'unknown')
                self.assertEqual(parse_structured_items(rows), [])
                self.assertIsNone(find_total(rows)[0])

    def test_missing_fields(self):
        for field in ('text', 'confidence', 'bbox'):
            with self.subTest(field=field):
                b = block(); del b[field]
                self.assertEqual(group_into_rows([b]), [])

    def test_non_dictionary(self):
        self.assertEqual(group_into_rows([None, 42, [], 'text']), [])

    def test_invalid_text(self):
        for value in (None, '', ' \n\t', 12, ['text'], True):
            with self.subTest(value=value):
                self.assertEqual(group_into_rows([block(text=value)]), [])

    def test_invalid_confidence(self):
        for value in (None, '0.99', True, -0.1, 1.01, float('nan'), float('inf'), -float('inf'), 10**400):
            with self.subTest(value=value):
                self.assertEqual(group_into_rows([block(confidence=value)]), [])

    def test_invalid_bbox_structure(self):
        for value in ([], {}, 'bbox', [1,2,3,4], [[0,0]]*3, [[0,0,0]]*4, [[0,0]]*5):
            with self.subTest(value=value):
                self.assertEqual(group_into_rows([block(bbox=value)]), [])

    def test_invalid_coordinates(self):
        for value in (None, '10', True, -1, float('nan'), float('inf'), 10**400):
            with self.subTest(value=value):
                b = block(); b['bbox'][0][0] = value
                self.assertEqual(group_into_rows([b]), [])

    def test_degenerate_geometry(self):
        for bbox in ([[0,0],[1,0],[1,0],[0,1]], [[0,0],[1,1],[2,2],[3,3]], [[0,0],[2,2],[0,2],[2,0]], [[0,0],[4,0],[1,1],[0,4]]):
            with self.subTest(bbox=bbox):
                self.assertEqual(group_into_rows([block(bbox=bbox)]), [])

    def test_valid_skewed_geometry(self):
        b = block(bbox=[[10,10],[200,13],[198,34],[8,30]])
        self.assertEqual(group_into_rows([b])[0][0]['text'], b['text'])
        b['bbox'].reverse()
        self.assertEqual(group_into_rows([b])[0][0]['text'], b['text'])

    def test_mixed_blocks(self):
        b = block()
        expected = group_into_rows([b])
        actual = group_into_rows([None, block(confidence='0.9'), b, {'text':'ИТОГ 999.00'}])
        self.assertEqual(actual, expected)
        self.assertEqual(parse_structured_items(actual), parse_structured_items(expected))

    def test_original_and_nested_coordinates_not_mutated(self):
        blocks = [block()]
        original = copy.deepcopy(blocks)
        rows = group_into_rows(blocks)
        self.assertEqual(blocks, original)
        rows[0][0]['bbox'][0][0] = 999
        self.assertEqual(blocks, original)

    def test_invalid_threshold(self):
        for value in (None, '15', True, -1, float('nan'), float('inf'), 10**400):
            with self.subTest(value=value):
                self.assertEqual(group_into_rows([block()], value), [])

    def test_tuple_coordinates_and_boundary_confidence(self):
        b = block(confidence=1, bbox=((0,0),(100,0),(100,20),(0,20)))
        self.assertEqual(group_into_rows((b,))[0][0]['confidence'], 1)
        self.assertEqual(group_into_rows([block(confidence=0)]), [])


if __name__ == '__main__':
    unittest.main()
