#!/usr/bin/env python3
# AFi: этап 8.7.4.2.2. Формирование полных файлов без изменения проекта.
import argparse
import hashlib
from pathlib import Path
import zipfile
import re

FILES = {
    'Models/TransactionItem.cs': ('e59eab300e505c2ebae3f3a9a49d32d3172abd21', 2),
    'Models/TransactionGroup.cs': ('108f5a330299ff7e9c56e23af3219f01c782ad74', 1),
    'ViewModels/MainViewModel.cs': ('83a5e681c026cdb20904eff93e6f6741bed37a97', 7),
    'ViewModels/TransactionEditViewModel.cs': ('f37fc52f9d9dfc5da92d6ac48128e04de42dcea1', 5),
    'ViewModels/HistoryViewModel.cs': ('25db49221802890a5fe1a91f7444f442eb99009f', 3),
    'Views/MainPage.xaml': ('000f8b06b3a9263a680e2c0e5eaa25b2cbac1bb7', 3),
    'Views/HistoryPage.xaml': ('50a66c781c4e29f73b50af9a9815beeec04198d0', 5),
    'Controls/TransactionDetailsPage.xaml': ('17de709241cae1bc4ab4d853f8d30c8c2d8f3218', 1),
}

def git_blob(data):
    return hashlib.sha1(f'blob {len(data)}\0'.encode() + data).hexdigest()

def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError(f'Expected exactly one occurrence: {old!r}')
    return text.replace(old, new, 1)

def transform(path, text, count):
    if text.count(':N0}') != count:
        raise ValueError(f'{path}: unexpected number of monetary formats')
    result = text.replace(':N0}', ':N2}')
    if path == 'Models/TransactionItem.cs':
        result = replace_once(result, '_quantityText = FormatDecimal(Quantity);', '_quantityText = Quantity.ToString("0.###", CultureInfo.InvariantCulture);')
        result = replace_once(result, '_unitPriceText = FormatDecimal(UnitPrice);', '_unitPriceText = UnitPrice.ToString("0.00", CultureInfo.InvariantCulture);')
        result, n = re.subn(r'var qtyText = Quantity == Math\.Floor\(Quantity\)\s*\? \(\(int\)Quantity\)\.ToString\(\)\s*: Quantity\.ToString\("0\.##"\);', 'var qtyText = Quantity.ToString("0.###");', result)
        if n != 1:
            raise ValueError('Unexpected quantity summary format')
        result, n = re.subn(r'    private static string FormatDecimal\(decimal value\)\s*\{\s*return value == Math\.Floor\(value\)\s*\? \(\(int\)value\)\.ToString\(\)\s*: value\.ToString\("0\.##", CultureInfo\.InvariantCulture\);\s*\}\n\n', '', result)
        if n != 1 or 'FormatDecimal(' in result:
            raise ValueError('Unexpected FormatDecimal helper')
    elif path in ('ViewModels/MainViewModel.cs', 'ViewModels/TransactionEditViewModel.cs'):
        var = 'transaction' if path.endswith('/MainViewModel.cs') else 'tx'
        result = replace_once(result, f'{var}.Amount.ToString("0.##", CultureInfo.InvariantCulture)', f'{var}.Amount.ToString("0.00", CultureInfo.InvariantCulture)')
    return result

def prepare(root, output):
    files = {}
    for path, (sha, count) in FILES.items():
        raw = (root / path).read_bytes()
        normalized = raw.replace(b'\r\n', b'\n')
        if git_blob(raw) != sha and git_blob(normalized) != sha:
            raise ValueError(f'{path}: local version differs from verified GitHub source. No archive created.')
        bom = normalized.startswith(b'\xef\xbb\xbf')
        text = normalized.decode('utf-8-sig')
        result = transform(path, text, count)
        if b'\r\n' in raw:
            result = result.replace('\n', '\r\n')
        files[path] = result.encode('utf-8-sig' if bom else 'utf-8')
        print(f'OK: {path} ({count} monetary formats)')
    # Write only after all eight files pass checks. Never overwrite existing archive.
    with zipfile.ZipFile(output, 'x', compression=zipfile.ZIP_DEFLATED) as z:
        for path, data in files.items():
            z.writestr(path, data)
    print(f'\nCreated: {output.resolve()}')
    print('Project files were not modified.')

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='Prepare 8 full AFi source files for monetary precision update.')
    parser.add_argument('--root', type=Path, default=Path(r'C:\AFi\AFi'))
    parser.add_argument('--output', type=Path, default=Path(__file__).resolve().with_name('AFi_precision_update.zip'))
    args = parser.parse_args()
    try:
        prepare(args.root, args.output)
    except (OSError, ValueError) as error:
        parser.exit(1, f'ERROR: {error}\n')
