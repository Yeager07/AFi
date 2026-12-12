"""Remove receipt QR/API functionality from AFi. Dry run by default.
Run from repository root; --apply writes only after complete preflight.
"""
import argparse
import difflib
import re
import subprocess
from pathlib import Path
from xml.etree import ElementTree as ET

DELETE = (
    'AFi/Services/QRCodeService.cs', 'AFi/Services/ReceiptApiService.cs',
    'AFi/Controls/QrCropPage.xaml', 'AFi/Controls/QrCropPage.xaml.cs',
    'AFi/Controls/ManualReceiptPage.xaml', 'AFi/Controls/ManualReceiptPage.xaml.cs',
    'AFi/Models/ManualReceiptInput.cs',
)
VMS = ('AFi/ViewModels/MainViewModel.cs', 'AFi/ViewModels/TransactionEditViewModel.cs')
REF = re.compile(r'QRCodeService|ReceiptApiService|QrCropPage|ManualReceipt(?:Page|Input)|ScanQRCode|EnterReceiptDataManual|ApplyReceiptFromQrRaw|DecodeFiscalQRCode|ToQrRaw|qrRaw|ZXing|BarcodeScanning|UseBarcodeReader|proverkacheka|\bReceiptData\b|\bReceiptItem\b', re.I)


def replace_one(s, pattern, replacement, label):
    result, count = re.subn(pattern, replacement, s, flags=re.M)
    if count != 1:
        raise ValueError(f'{label}: expected exactly one match, got {count}')
    return result


def read(path):
    raw = path.read_bytes()
    return raw, raw.decode('utf-8-sig').replace('\r\n', '\n')


def encode(raw, s):
    if b'\r\n' in raw:
        s = s.replace('\n', '\r\n')
    return (b'\xef\xbb\xbf' if raw.startswith(b'\xef\xbb\xbf') else b'') + s.encode('utf-8')


def transform_vm(s):
    for t, field, arg in [('IQRCodeService', '_qrCodeService', 'qrCodeService'), ('IReceiptApiService', '_receiptApiService', 'receiptApiService')]:
        s = replace_one(s, rf'^    private readonly {t} {field};[^\n]*\n', '', field)
        s = replace_one(s, rf'\b{t} {arg},[ \t]*(?:\n[ \t]*)?', '', arg)
        s = replace_one(s, rf'^        {field} = {arg};[^\n]*\n', '', field+' assignment')
    # The confirmation helper is also used by OCR and must remain.
    s = replace_one(s, r'^    // ==================== Сканирование QR и загрузка позиций ====================\n', '    // ==================== Загрузка позиций чека ====================\n', 'section heading')
    start = '    /// <summary>\n    /// Загружает чек по qrraw-строке'
    end = '    // ==================== OCR ===================='
    if s.count(start) != 1 or s.count(end) != 1:
        raise ValueError('QR method section changed; inspect manually')
    a, b = s.index(start), s.index(end)
    segment = s[a:b]
    for method in ('ApplyReceiptFromQrRawAsync', 'ScanQRCodeAsync', 'ScanQRCodeManualAsync', 'EnterReceiptDataManualAsync'):
        if not re.search(r'private async Task '+method+r'\(', segment):
            raise ValueError('Missing expected QR method: '+method)
    if a >= b or 'RecognizeReceiptWithOcrAsync' in segment or segment.count('[RelayCommand]') != 3:
        raise ValueError('Unexpected QR section layout')
    return s[:a]+s[b:]


def transform(path, s):
    if path in VMS:
        return transform_vm(s)
    if path.endswith('/ITransactionFormViewModel.cs'):
        for name in ('ScanQRCodeCommand', 'ScanQRCodeManualCommand', 'EnterReceiptDataManualCommand'):
            s = replace_one(s, rf'^    IAsyncRelayCommand {name} \{{ get; \}}\n', '', name)
        if 'RecognizeReceiptWithOcrCommand' not in s:
            s = replace_one(s, r'^(    IAsyncRelayCommand RemoveReceiptCommand \{ get; \}\n)', r'\1    IAsyncRelayCommand RecognizeReceiptWithOcrCommand { get; }\n', 'OCR interface command')
        return s
    if path.endswith('/TransactionFormView.xaml'):
        p = r'(?s)<!-- Ряд 1: QR-сканирование -->\s*<Grid\b[^>]*>.*?</Grid>\s*<!-- Ряд 2: OCR и ручной ввод реквизитов -->\s*<Grid\b[^>]*>(.*?)</Grid>'
        def button(m):
            body = m.group(1)
            matches = re.findall(r'<Button\b[^>]*?/>', body, re.S)
            keep = [b for b in matches if 'RecognizeReceiptWithOcrCommand' in b]
            if len(matches) != 2 or len(keep) != 1 or 'EnterReceiptDataManualCommand' not in body:
                raise ValueError('Unexpected OCR button layout')
            return '<!-- Распознавание чека -->\n            '+keep[0].replace(' Grid.Column="0"','').replace('🔍 Распознать (OCR)', '🔍 Распознать чек')
        return replace_one(s,p,button,'receipt buttons')
    if path.endswith('/MauiProgram.cs'):
        for p in (r'^using ZXing\.Net\.Maui\.Controls;\n', r'^ *\.UseBarcodeReader\(\)[^\n]*\n', r'^ *// Оставляем только QR-сервисы\n', r'^ *builder\.Services\.AddSingleton<IQRCodeService, QRCodeService>\(\);\n', r'^ *builder\.Services\.AddSingleton<IReceiptApiService, ReceiptApiService>\(\);\n'):
            s = replace_one(s,p,'', 'DI / barcode startup')
        return s
    if path.endswith('/AFi.csproj'):
        for package in ('ZXing.Net.Maui.Controls','BarcodeScanning.Native.Maui'):
            s = replace_one(s, rf'^[ \t]*<PackageReference Include="{re.escape(package)}"[^\n]*/>\n', '', package)
        return s
    raise ValueError('Unexpected file '+path)


EDIT = (*VMS, 'AFi/ViewModels/ITransactionFormViewModel.cs', 'AFi/Controls/TransactionFormView.xaml', 'AFi/MauiProgram.cs', 'AFi/AFi.csproj')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--apply', action='store_true')
    args = parser.parse_args()
    root = Path.cwd()
    if not (root/'AFi/AFi.csproj').is_file():
        raise ValueError('Run from repository root (C:\\AFi)')
    # Inventory all tracked and non-ignored files; never read private fixture data.
    names = subprocess.check_output(['git','ls-files','-z','--cached','--others','--exclude-standard']).decode('utf-8').split('\0')
    changes = {}
    for name in EDIT:
        raw,s = read(root/name)
        new = transform(name,s)
        if name.endswith(('.xaml','.csproj')):
            ET.fromstring(new)
        if name in VMS:
            # Preserve the already integrated date logic and OCR method verbatim.
            marker = '    // ==================== OCR ===================='
            if s.split(marker,1)[1] != new.split(marker,1)[1] or 'TryGetPurchaseDate' not in new:
                raise ValueError(name+': OCR/date integration not preserved or not installed')
        changes[name] = (raw,encode(raw,new))
    for name in DELETE:
        changes[name] = ((root/name).read_bytes(),None)
    residual=[]
    extensions={'.cs','.xaml','.csproj','.props','.targets','.xml','.json','.config','.resx','.yml','.yaml'}
    for name in sorted(set(names)|set(changes)):
        if not name or Path(name).suffix.lower() not in extensions or not name.startswith('AFi/'):
            continue
        if name.startswith(('AFi/ocr/','AFi/ocr_env/')) or any(x in Path(name).parts for x in ('bin','obj','.git','fixtures_private')):
            continue
        if name in changes:
            data=changes[name][1]
        else:
            p=root/name
            if not p.is_file(): continue
            data=p.read_bytes()
        if data is None: continue
        s=data.decode('utf-8-sig')
        for i,line in enumerate(s.splitlines(),1):
            if REF.search(line):
                residual.append(f'{name}:{i}')
    if residual:
        raise ValueError('Remaining QR/API references; no files written:\n'+'\n'.join(residual))
    for name,(old,new) in changes.items():
        print(('DELETE ' if new is None else 'EDIT   ')+name)
    if not args.apply:
        print(f'Dry run: {len(EDIT)} edits, {len(DELETE)} deletions; no changes written.')
        return
    # Verify original bytes before writing. Roll back on ordinary I/O exceptions.
    for name,(old,new) in changes.items():
        if (root/name).read_bytes()!=old:
            raise ValueError('File changed during preflight: '+name)
    touched=[]
    try:
        for name,(old,new) in changes.items():
            touched.append(name)
            if new is None: (root/name).unlink()
            else: (root/name).write_bytes(new)
    except Exception:
        for name in reversed(touched):
            (root/name).write_bytes(changes[name][0])
        raise
    print(f'Applied: {len(EDIT)} edits, {len(DELETE)} deletions.')


if __name__ == '__main__':
    try:
        main()
    except (OSError,ValueError,subprocess.CalledProcessError,ET.ParseError) as e:
        raise SystemExit(str(e))
