"""Локальное обновление AFi v3.12.8.2. По умолчанию только проверка."""
import argparse
from pathlib import Path
import difflib


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError(f'Ожидалось ровно одно совпадение: {old!r}')
    return text.replace(old, new, 1)


def server(text):
    for old, new in [
        ('# Версия 2.2 (декабрь 2026).', '# Версия 2.3 (декабрь 2026).\n# Изменение: дата и время покупки в ответе OCR.'),
        ('    detect_receipt_type,\n', '    detect_receipt_type,\n    extract_receipt_datetime,\n'),
        ('"service_version": "2.2"', '"service_version": "2.3"'),
        ('        items = parse_structured_items(rows)\n', '        items = parse_structured_items(rows)\n        receipt_datetime = None\n        if items:\n            try:\n                receipt_datetime = extract_receipt_datetime(rows)\n            except Exception as exc:\n                # Не прерываем успешное распознавание позиций из-за даты.\n                print(f"[OCR] Ошибка извлечения даты: {type(exc).__name__}")\n'),
        ('            "receipt_total": total,\n', '            "receipt_total": total,\n            "receipt_datetime": receipt_datetime,\n'),
    ]:
        text = replace_once(text, old, new)
    compile(text, 'app.py', 'exec')
    return text


def service(text):
    text = replace_once(text, 'using System.Net.Http.Headers;', 'using System.Globalization;\nusing System.Net.Http.Headers;')
    return replace_once(text, 'public class OcrResult\n{', '''public class OcrResult
{
    [JsonPropertyName("receipt_datetime")]
    public string? ReceiptDateTime { get; set; }

    public bool TryGetPurchaseDate(out DateTime date)
    {
        date = default;
        if (!DateTime.TryParseExact(ReceiptDateTime,
                new[] { "yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            || parsed.Date > DateTime.Today)
            return false;

        date = parsed.Date;
        return true;
    }
''')


def viewmodel(text):
    return replace_once(text, '                RefreshItemsTotal();\n                StatusMessage = $"Распознано {items.Count} позиций (OCR)";', '''                RefreshItemsTotal();
                if (result.TryGetPurchaseDate(out var purchaseDate))
                {
                    MaxDate = DateTime.Today;
                    Date = purchaseDate;
                }
                StatusMessage = $"Распознано {items.Count} позиций (OCR)";''')


TRANSFORMS = {
    'AFi/ocr/app.py': server,
    'AFi/Services/OcrService.cs': service,
    'AFi/ViewModels/MainViewModel.cs': viewmodel,
    'AFi/ViewModels/TransactionEditViewModel.cs': viewmodel,
}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--root', type=Path, default=Path.cwd())
    p.add_argument('--apply', action='store_true')
    args = p.parse_args()
    changes = []
    for rel, transform in TRANSFORMS.items():
        path = args.root / rel
        raw = path.read_bytes()
        original = raw.decode('utf-8-sig')
        newline = '\r\n' if '\r\n' in original else '\n'
        old = original.replace('\r\n', '\n')
        new = transform(old)
        print(''.join(difflib.unified_diff(old.splitlines(True), new.splitlines(True), fromfile=rel, tofile=rel)), end='')
        encoded = new.replace('\n', newline).encode('utf-8-sig' if raw.startswith(b'\xef\xbb\xbf') else 'utf-8')
        changes.append((path, encoded))
    if args.apply:
        for path, data in changes:
            path.write_bytes(data)
        print('Updated 4 files.')
    else:
        print('Dry run: 4 files checked; no changes written.')


if __name__ == '__main__':
    main()
