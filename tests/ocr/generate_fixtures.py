"""Generate private OCR parity fixtures. Never publish raw OCR data."""
import argparse
import hashlib
import importlib.util
import json
from pathlib import Path

VERSION = '3.12.7.5'
PARSER_SHA256 = '93f726f325ad50dd52af5d5ebee81ad22d000978dd4d0478e1e9448ec40b2d13'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_parser(path):
    if digest(path) != PARSER_SHA256:
        raise ValueError('Parser SHA-256 differs from frozen baseline')
    spec = importlib.util.spec_from_file_location('afi_baseline', path)
    module = importlib.util.module_from_spec(spec)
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
                total=round(sum(i['total'] for i in items), 2), items=items)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--parser', type=Path, required=True)
    ap.add_argument('--archive', type=Path, required=True, help='Extracted audit directory with results.json')
    ap.add_argument('--phone', type=Path, required=True)
    ap.add_argument('--output', type=Path, required=True)
    args = ap.parse_args()
    parser = load_parser(args.parser)
    archive = read(args.archive/'results.json')
    phones = sorted(args.phone.glob('receipt_*.json'))
    if len(archive) != 50 or len(phones) != 23:
        raise ValueError('Expected exactly 50 archive and 23 phone inputs')
    sources = [('archive', e['slug'], args.archive/e['slug']/'blocks.json') for e in archive]
    sources += [('phone', f'phone_{i:03d}', p) for i,p in enumerate(phones,1)]
    args.output.mkdir(parents=True, exist_ok=False)
    entries = []
    for source, ident, path in sources:
        raw = read(path)
        blocks = raw['blocks'] if isinstance(raw, dict) else raw
        expected = evaluate(parser, blocks)
        rel = f'{source}/{ident}.json'
        target = args.output/rel
        write(target, dict(schema_version=1, id=ident, source=source, parser_version=VERSION,
                           input={'blocks': blocks}, expected=expected))
        entries.append(dict(id=ident, source=source, path=rel, sha256=digest(target),
                            blocks=len(blocks), items=len(expected['items'])))
    write(args.output/'manifest.json', dict(schema_version=1, parser_version=VERSION,
          parser_sha256=PARSER_SHA256, privacy='private_raw_ocr_do_not_publish', fixtures=entries))
    print(f'Generated {len(entries)} fixtures, {sum(e["items"] for e in entries)} items')


if __name__ == '__main__':
    main()
