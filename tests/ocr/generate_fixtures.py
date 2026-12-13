"""Generate private OCR parity fixtures. Never publish raw OCR data."""
import argparse
from datetime import date
import sys
from copy import deepcopy
import hashlib
import importlib.util
import json
from pathlib import Path

VERSION = '3.12.8.1.1'
AS_OF = date(2026, 12, 13)
OLD_SHA = '93f726f325ad50dd52af5d5ebee81ad22d000978dd4d0478e1e9448ec40b2d13'
RETRY_SHA = 'c8a6e7e0bf66c49ff0490ccaf5a5465dde3978765c2a8445e9c77d362dd444a8'
PARSER_SHA256 = '1fc64093bc6d04b5786867b132e92e1dfaa8e7238e3c71f9333bbbe886921085'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_parser(path):
    if digest(path) != PARSER_SHA256:
        raise ValueError('Parser SHA-256 differs from frozen baseline')
    spec = importlib.util.spec_from_file_location('extract_items', path)
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def write(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False)+'\n', encoding='utf-8')


def evaluate(parser, blocks):
    rows = parser.group_into_rows(blocks)
    kind = parser.detect_receipt_type(rows)
    items = parser.parse_structured_items(rows)
    total, _ = parser.find_total(rows)
    return dict(receipt_type=kind, receipt_total=total,
                total=round(sum(i['total'] for i in items), 2), items=items,
                receipt_datetime=parser.extract_receipt_datetime(rows, today=AS_OF))


def load_retry(path):
    if digest(path) != RETRY_SHA:
        raise ValueError('Retry module SHA-256 differs from frozen baseline')
    spec = importlib.util.spec_from_file_location('receipt_date_retry', path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def replay(parser, retry, fixture, case):
    from PIL import Image
    rows = parser.group_into_rows(fixture['input']['blocks'])
    before = deepcopy(rows)
    attempts = iter(case['attempts'])
    calls = []
    def recognize(image):
        calls.append(image.size)
        return [next(attempts)]
    # Synthetic pixels: only geometry and decision logic are replayed.
    image = Image.new('RGB', tuple(case['oriented_size']), 'white')
    result, info = retry.retry_receipt_datetime(rows, image, case['ocr_size'], recognize, today=AS_OF)
    if rows != before or len(calls) != 2:
        raise ValueError('Retry mutated rows or did not execute both passes')
    return {'receipt_datetime': result, 'status': info['status'], 'raw': info.get('raw'), 'row_index': info.get('row_index')}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    for name in ('parser','retry','previous','retry-dump','output'):
        ap.add_argument('--'+name, type=Path, required=True)
    args = ap.parse_args()
    parser = load_parser(args.parser)
    retry = load_retry(args.retry)
    old = read(args.previous/'manifest.json')
    entries = old['fixtures']
    if old['schema_version'] != 1 or old['parser_sha256'] != OLD_SHA or len(entries)!=73 or len({e['id'] for e in entries})!=73 or len({e['path'] for e in entries})!=73 or sum(e['source']=='archive' for e in entries)!=50 or sum(e['source']=='phone' for e in entries)!=23:
        raise ValueError('Invalid v1 manifest')
    new = []
    data = {}
    for e in entries:
        source = (args.previous/e['path']).resolve()
        if not source.is_relative_to(args.previous.resolve()) or digest(source)!=e['sha256']:
            raise ValueError('Old fixture integrity failure')
        f = read(source)
        if f['schema_version']!=1 or f['parser_version']!='3.12.7.5' or any(f[k]!=e[k] for k in ('id','source')):
            raise ValueError('Old fixture metadata mismatch')
        actual = evaluate(parser,f['input']['blocks'])
        dt = actual.pop('receipt_datetime')
        if actual != f['expected'] or len(actual['items'])!=e['items'] or len(f['input']['blocks'])!=e['blocks']:
            raise ValueError('Financial regression or counts mismatch: '+e['id'])
        f.update(schema_version=2, parser_version=VERSION)
        f['expected']['receipt_datetime'] = dt
        data[e['path']] = f
    dump = read(args.retry_dump)
    matches = sorted(k for k,f in data.items() if f['input']['blocks']==dump['blocks'])
    if not matches or dump['date_retry']['status']!='accepted' or dump['receipt_datetime']!='2026-11-08T23:14':
        raise ValueError('Unexpected retry source')
    base = data[matches[-1]]
    if base['expected']['receipt_datetime'] is not None or any(base['expected'][k]!=dump[k] for k in ('items','total','receipt_type','receipt_total')):
        raise ValueError('Retry source differs financially')
    case = dict(schema_version=2, id='magnit_2_date_retry', fixture_path=matches[-1], matching_fixture_paths=matches, oriented_size=list(reversed(dump['image_size_original'])) if dump['exif_orientation'] in (5,6,7,8) else dump['image_size_original'], ocr_size=dump['image_size_ocr'], attempts=dump['date_retry']['attempts'], expected={'receipt_datetime':dump['receipt_datetime'],'status':'accepted','raw':dump['date_retry']['raw'],'row_index':dump['date_retry']['row_index']})
    if replay(parser,retry,base,case)!=case['expected']:
        raise ValueError('Recorded retry mismatch')
    args.output.mkdir(parents=True,exist_ok=False)
    for e in entries:
        target=args.output/e['path']; write(target,data[e['path']]); new.append(dict(e,sha256=digest(target)))
    target=args.output/'retry/magnit_2_date_retry.json'; write(target,case)
    write(args.output/'manifest.json',dict(schema_version=2,parser_version=VERSION,parser_sha256=PARSER_SHA256,retry_sha256=RETRY_SHA,as_of=AS_OF.isoformat(),privacy='private_raw_ocr_do_not_publish',fixtures=new,retry_cases=[{'path':'retry/magnit_2_date_retry.json','sha256':digest(target)}]))
    print(f'Generated {len(new)} fixtures, {sum(e["items"] for e in new)} items, 1 retry case')


if __name__ == '__main__':
    main()
