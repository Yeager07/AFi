# ============================================================
# test_parser.py — Регрессионный тест парсера чеков AFi
# ============================================================
# Этап 8.7.1. Использует сохранённые OCR-блоки без PaddleOCR.
# Исходный аудит не изменяется. Отчёт сохраняется отдельно.
# v3.9: внутреннее расхождение суммы независимо от наличия ИТОГО.
# v3.8.1: отдельная диагностика суммы Quantity * UnitPrice как в AFi.
# ============================================================

import argparse
import json
import math
from collections import Counter
from decimal import Decimal, ROUND_HALF_EVEN
from pathlib import Path


# ============================================================
# Настройки и загрузка данных
# ============================================================

DEFAULT_AUDIT = Path(__file__).resolve().parent.parent / 'dataset' / 'audit'
MATCH_TOLERANCE_RUB = 2.0
MATCH_TOLERANCE_PCT = 0.01
ITEM_TOLERANCE_RUB = 0.01
# Независимые эталоны по оригиналам фотографий; старый аудит не переписываем.
VERIFIED_RECEIPT_TOTALS = {'025_Magnit_2': Decimal('129.99'),
                           '015_Faberlik_1': Decimal('2072'), '016_Faberlik_2': Decimal('989')}
# Эталоны (количество, цена, стоимость), подтверждённые фотографиями.
VERIFIED_FORM_ITEMS = {
    '015_Faberlik_1': [(1,559,559),(1,444,444),(1,599,599),(1,2,2),(1,319,319),(1,149,149)],
    '016_Faberlik_2': [(1,180,180),(1,87,87),(2,311,622),(1,.25,.25),(1,.25,.25),(1,.5,.5),(1,99,99)],
}
SUCCESS = {'match', 'inferred'}
STATUSES = ('match', 'inferred', 'mismatch', 'empty', 'error')
LABELS = {'match': 'OK', 'inferred': 'INFERRED', 'mismatch': 'MISMATCH',
          'empty': 'EMPTY', 'error': 'ERROR'}


def load_json(path: Path):
    with path.open(encoding='utf-8-sig') as file:
        return json.load(file)


def saved_status(result: dict) -> str:
    if result.get('error'):
        return 'error'
    if not result['items_count']:
        return 'empty'
    if result.get('sum_matches') is True:
        return 'match'
    if result.get('sum_matches') is False:
        return 'mismatch'
    if result.get('total_inferred'):
        return 'inferred'
    return 'mismatch'


def compare_items(expected: list, actual: list) -> bool:
    # Сравниваем порядок, названия и числовые поля без ошибок float.
    if len(expected) != len(actual):
        return False
    for old, new in zip(expected, actual):
        for field in ('name', 'name_raw'):
            if old.get(field) != new.get(field):
                return False
        for field in ('quantity', 'price', 'total'):
            if not math.isclose(float(old[field]), float(new[field]),
                                rel_tol=0.0, abs_tol=1e-8):
                return False
    return True


# ============================================================
# Проверка одной позиции и одного чека
# ============================================================


def item_warnings(items: list) -> list:
    warnings = []
    for index, item in enumerate(items, start=1):
        quantity = float(item['quantity'])
        price = float(item['price'])
        total = float(item['total'])
        if abs(quantity * price - total) > ITEM_TOLERANCE_RUB + 1e-8:
            warnings.append({'index': index, 'name': item['name'],
                             'quantity': quantity, 'price': price,
                             'total': total, 'calculated': round(quantity * price, 2)})
    return warnings


def calculation_metrics(items: list, receipt_total: float | None) -> dict:
    # TransactionItem.Total = Quantity * UnitPrice (decimal).
    # RefreshItemsTotal суммирует без промежуточного округления.
    raw_sum = sum((Decimal(str(item['quantity'])) * Decimal(str(item['price']))
                   for item in items), Decimal('0'))
    # Старые вызовы метрики могут передавать только quantity и price.
    raw_items_sum = (sum((Decimal(str(item['total'])) for item in items), Decimal('0'))
                     if all(item.get('total') is not None for item in items) else None)
    internal_diff = None if raw_items_sum is None else raw_sum - raw_items_sum
    calculated_sum = raw_sum.quantize(Decimal('0.01'), rounding=ROUND_HALF_EVEN)
    diff = None if receipt_total is None else raw_sum - Decimal(str(receipt_total))
    # Та же граница 0.01, что в RefreshAmountMismatch; отдельно от аудита.
    warning = bool(items) and diff is not None and abs(diff) >= Decimal('0.01')
    return {'receipt_total': receipt_total,
            'calculated_sum': float(calculated_sum),
            'calculated_diff': None if diff is None else float(
                diff.quantize(Decimal('0.01'), rounding=ROUND_HALF_EVEN)),
            'calculation_warning': warning,
            'internal_diff': None if internal_diff is None else float(
                internal_diff.quantize(Decimal('0.01'), rounding=ROUND_HALF_EVEN)),
            'internal_warning': bool(items) and internal_diff is not None
            and abs(internal_diff) >= Decimal('0.01')}


def run_receipt(audit_dir: Path, baseline: dict, parser) -> dict:
    slug = baseline['slug']
    folder = audit_dir / slug
    result = {'slug': slug, 'baseline_status': saved_status(baseline),
              'baseline_sum': baseline['items_sum'], 'status': 'error',
              'items_equal': False, 'warnings': [], 'baseline_warnings': [],
              'error': None}
    try:
        blocks = load_json(folder / 'blocks.json')
        expected = load_json(folder / 'items.json')
        rows = parser.group_into_rows(blocks)
        receipt_type = parser.detect_receipt_type(rows)
        items = parser.parse_structured_items(rows)
        items_sum = round(sum(float(item['total']) for item in items), 2)
        total, _ = parser.find_total(rows)
        # Повторяем критерии audit_dataset.py v3.0.
        if not items:
            status = 'empty'
        elif items_sum <= 0:
            status = 'mismatch'
        elif total is None:
            status = 'inferred'
        else:
            tolerance = max(MATCH_TOLERANCE_RUB, total * MATCH_TOLERANCE_PCT)
            status = 'match' if abs(items_sum - total) <= tolerance else 'mismatch'

        verified_total = VERIFIED_RECEIPT_TOTALS.get(slug)
        if verified_total is not None:
            verified_match = (total is not None and Decimal(str(total)) == verified_total
                              and Decimal(str(items_sum)) == verified_total)
            if slug in VERIFIED_FORM_ITEMS:
                observed = sorted(tuple(Decimal(str(i[k])) for k in ('quantity','price','total')) for i in items)
                reference = sorted(tuple(Decimal(str(v)) for v in i) for i in VERIFIED_FORM_ITEMS[slug])
                result['verified_items_match'] = observed == reference
                verified_match = verified_match and result['verified_items_match']
            result.update(verified_total=float(verified_total), verified_total_matches=verified_match)
            if not verified_match:
                status = 'mismatch'

        result.update(status=status, receipt_type=receipt_type,
                      items_count=len(items), items_sum=items_sum,
                      total_found=total, items_equal=compare_items(expected, items),
                      warnings=item_warnings(items), baseline_warnings=item_warnings(expected),
                      items=items, **calculation_metrics(items, total))
    except Exception as error:
        result['error'] = f'{type(error).__name__}: {error}'
    return result


# ============================================================
# Вывод отчёта
# ============================================================


def main() -> int:
    cli = argparse.ArgumentParser(description='Регрессия парсера AFi без OCR')
    cli.add_argument('--audit-dir', type=Path, default=DEFAULT_AUDIT)
    cli.add_argument('--strict', action='store_true',
                     help='Требовать совпадения всех позиций и статусов с аудитом')
    args = cli.parse_args()
    audit_dir = args.audit_dir.resolve()
    try:
        import extract_items as parser
        baseline = load_json(audit_dir / 'results.json')
        if not isinstance(baseline, list) or not baseline:
            raise ValueError('results.json должен содержать непустой список чеков')
        slugs = [entry['slug'] for entry in baseline]
        if len(set(slugs)) != len(slugs):
            raise ValueError('Повторяющиеся slug в results.json')
        if any(Path(slug).name != slug or slug in ('.', '..') for slug in slugs):
            raise ValueError('Некорректный slug в results.json')
    except (OSError, ValueError, KeyError, TypeError, ImportError) as error:
        print(f'Ошибка подготовки: {error}')
        return 2

    results = [run_receipt(audit_dir, entry, parser) for entry in baseline]
    before = Counter(result['baseline_status'] for result in results)
    after = Counter(result['status'] for result in results)
    regressions = [r['slug'] for r in results
                   if r['baseline_status'] in SUCCESS and r['status'] not in SUCCESS]
    improvements = [r['slug'] for r in results
                    if r['baseline_status'] not in SUCCESS and r['status'] in SUCCESS]
    changed = [r['slug'] for r in results if not r['items_equal']]
    status_changes = [r['slug'] for r in results if r['status'] != r['baseline_status']]

    print('\n=== AFi: регрессия парсера ===')
    for r in results:
        flag = ' SAME' if r['items_equal'] else ' CHANGED'
        print(f"{r['slug']}: {LABELS[r['baseline_status']]} -> {LABELS[r['status']]}"
              f" | {r.get('items_count', 0)} поз. | {r.get('items_sum', 0):.2f} RUB"
              f" |{flag} | warnings: {len(r['warnings'])}")
        if 'verified_total' in r:
            print(f"  Эталон по фотографии: {r['verified_total']:.2f} RUB — "
                  + ('OK' if r['verified_total_matches'] else 'MISMATCH'))
        if r['error']:
            print(f"  {r['error']}")
        elif r.get('calculation_warning'):
            print(f"  CALCULATION WARNING: receipt={r['receipt_total']:.2f}"
                  f" | items={r['items_sum']:.2f} | calculated={r['calculated_sum']:.2f}"
                  f" | diff={r['calculated_diff']:+.2f}")
        if r.get('internal_warning'):
            print(f"  INTERNAL WARNING: items={r['items_sum']:.2f}"
                  f" | calculated={r['calculated_sum']:.2f}"
                  f" | diff={r['internal_diff']:+.2f}")

    count = len(results)
    old_success = sum(before[s] for s in SUCCESS)
    new_success = sum(after[s] for s in SUCCESS)
    print('\n=== Сводка (было -> стало) ===')
    for status in STATUSES:
        print(f'{LABELS[status]:10} {before[status]:3} -> {after[status]:3}')
    print(f'Успешно: {old_success}/{count} ({old_success/count:.0%}) -> '
          f'{new_success}/{count} ({new_success/count:.0%})')
    print(f'Совпадение позиций: {count-len(changed)}/{count}')
    print(f'Регрессии: {len(regressions)}; улучшения: {len(improvements)}')
    print(f'Изменены позиции: {len(changed)}; изменены статусы: {len(status_changes)}')
    print(f'Предупреждения quantity*price: '
          f'{sum(len(r["baseline_warnings"]) for r in results)} -> '
          f'{sum(len(r["warnings"]) for r in results)}')

    calculation_warnings = [r['slug'] for r in results if r.get('calculation_warning')]
    calculation_unverified = [r['slug'] for r in results
                              if r['status'] != 'error' and r.get('receipt_total') is None]
    print(f'Предупреждения расчёта AFi: {len(calculation_warnings)}; '
          f'без распознанного ИТОГО: {len(calculation_unverified)}')

    internal_warnings = [r['slug'] for r in results if r.get('internal_warning')]
    print(f'Предупреждения внутренней суммы: {len(internal_warnings)}')
    report = {'count': count, 'internal_warnings': internal_warnings, 'calculation_warnings': calculation_warnings,
              'calculation_unverified': calculation_unverified, 'before': dict(before), 'after': dict(after),
              'regressions': regressions, 'improvements': improvements,
              'changed_items': changed, 'changed_statuses': status_changes,
              'receipts': results}
    output = audit_dir.parent / 'parser_regression.json'
    try:
        output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    except OSError as error:
        print(f'Ошибка сохранения отчёта: {error}')
        return 2
    print(f'Отчёт: {output}')
    if after['error']:
        return 2
    if regressions or any(r.get('verified_total_matches') is False for r in results) or (args.strict and (changed or status_changes)):
        return 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
