"""Read-only parity check, including manifest integrity and exact numeric equality."""
import argparse
import json
from decimal import Decimal
from pathlib import Path
from generate_fixtures import digest, evaluate, load_parser, PARSER_SHA256, VERSION, AS_OF, RETRY_SHA, load_retry, replay


def read(path):
    return json.loads(path.read_text(encoding='utf-8'), parse_float=Decimal)


def canonical(value):
    return json.loads(json.dumps(value, ensure_ascii=False, allow_nan=False), parse_float=Decimal)


def equal(a, b):
    if isinstance(a, bool) or isinstance(b, bool):
        return type(a) is type(b) and a == b
    if isinstance(a, dict) and isinstance(b, dict):
        return a.keys() == b.keys() and all(equal(a[k], b[k]) for k in a)
    if isinstance(a, list) and isinstance(b, list):
        return len(a) == len(b) and all(equal(x, y) for x,y in zip(a,b))
    return a == b


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--parser', type=Path, required=True)
    ap.add_argument('--retry', type=Path, required=True)
    ap.add_argument('--fixtures', type=Path, required=True)
    args = ap.parse_args()
    parser = load_parser(args.parser)
    retry = load_retry(args.retry)
    manifest = read(args.fixtures/'manifest.json')
    entries = manifest['fixtures']
    if (manifest['schema_version'] != 2 or manifest['as_of'] != AS_OF.isoformat() or manifest['retry_sha256'] != RETRY_SHA or len(manifest['retry_cases']) != 1 or manifest['parser_version'] != VERSION
            or manifest['parser_sha256'] != PARSER_SHA256 or len(entries) != 73
            or len({e['id'] for e in entries}) != 73 or len({e['path'] for e in entries}) != 73
            or sum(e['source']=='archive' for e in entries)!=50
            or sum(e['source']=='phone' for e in entries)!=23):
        raise ValueError('Invalid manifest')
    failed = 0
    items = 0
    dates = times = 0
    for e in entries:
        try:
            path = (args.fixtures/e['path']).resolve()
            if not path.is_relative_to(args.fixtures.resolve()) or digest(path) != e['sha256']:
                raise ValueError('File integrity failure')
            fixture = read(path)
            if any(fixture[k]!=e[k] for k in ('id','source')) or fixture['schema_version']!=2 or fixture['parser_version']!=VERSION:
                raise ValueError('Fixture metadata mismatch')
            # Use ordinary JSON float input, exactly as the OCR service does.
            blocks = json.loads(path.read_text(encoding='utf-8'))['input']['blocks']
            actual = canonical(evaluate(parser, blocks))
            if not equal(actual, fixture['expected']):
                raise ValueError('Result differs from baseline')
            if len(blocks)!=e['blocks'] or len(actual['items'])!=e['items']:
                raise ValueError('Manifest counts differ')
            items += len(actual['items'])
            dt = actual['receipt_datetime']
            dates += int(dt is not None)
            times += int(dt is not None and 'T' in dt)
        except Exception as exc:
            failed += 1
            print(f'FAIL {e["id"]}: {type(exc).__name__}')
    print(f'PASS {len(entries)-failed}/{len(entries)}; items={items}; failures={failed}')
    print(f'Dates={dates}; with_time={times}; date_only={dates-times}; missing={len(entries)-failed-dates}')
    try:
        e = manifest['retry_cases'][0]
        path = (args.fixtures/e['path']).resolve()
        if not path.is_relative_to(args.fixtures.resolve()) or digest(path)!=e['sha256']:
            raise ValueError('Retry integrity failure')
        case = json.loads(path.read_text(encoding='utf-8'))
        matches = [f for f in entries if f['path']==case['fixture_path']]
        if len(matches)!=1 or case['schema_version']!=2:
            raise ValueError('Invalid retry reference')
        basepath = (args.fixtures/matches[0]['path']).resolve()
        if not basepath.is_relative_to(args.fixtures.resolve()) or digest(basepath)!=matches[0]['sha256']:
            raise ValueError('Retry base integrity failure')
        base = json.loads(basepath.read_text(encoding='utf-8'))
        if not equal(canonical(replay(parser,retry,base,case)),canonical(case['expected'])):
            raise ValueError('Retry result mismatch')
        print('RETRY PASS 1/1')
    except Exception as exc:
        failed += 1
        print(f'RETRY FAIL: {type(exc).__name__}')
    return int(bool(failed))


if __name__ == '__main__':
    raise SystemExit(main())
