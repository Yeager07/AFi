"""AFi: add receipt preview to both transaction forms. Run from repository root."""
import argparse
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError(f'Expected exactly one occurrence of: {old[:100]!r}')
    return text.replace(old, new, 1)


ANCHOR = '    [RelayCommand]\n    private async Task RecognizeReceiptWithOcrAsync()'
MAIN = '''    [RelayCommand]
    private async Task PreviewReceiptAsync()
    {
        if (IsBusy || !HasReceipt || CurrentReceiptImageSource is not { } source) return;
        await _dialogs.ShowReceiptAsync(source);
    }

'''
EDIT = '''    [RelayCommand]
    private async Task PreviewReceiptAsync()
    {
        if (IsBusy || !HasReceipt || CurrentReceiptImageSource is not { } source) return;
        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is null) return;
        var navigation = page.Navigation;
        var top = navigation.ModalStack.LastOrDefault();
        if (top is Controls.ReceiptViewerPage) return;
        await (top?.Navigation ?? navigation).PushModalAsync(new Controls.ReceiptViewerPage(source));
    }

'''
# The main form's existing dialog service pushes a modal and returns immediately;
# prevent opening another viewer while it is already on the stack.
MAIN = MAIN.replace('        await _dialogs.ShowReceiptAsync(source);', '''        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is null || page.Navigation.ModalStack.LastOrDefault() is Controls.ReceiptViewerPage) return;
        await _dialogs.ShowReceiptAsync(source);''')
OLD_IMAGE = '''                <Image Source="{Binding CurrentReceiptImageSource}"
                       Aspect="AspectFill" />'''
NEW_IMAGE = '''                <Border.GestureRecognizers>
                    <TapGestureRecognizer Command="{Binding PreviewReceiptCommand}" />
                </Border.GestureRecognizers>
                <Grid>
                    <Image Source="{Binding CurrentReceiptImageSource}"
                           Aspect="AspectFill" InputTransparent="True"
                           SemanticProperties.Description="Фото чека. Нажмите для просмотра" />
                    <Border BackgroundColor="#B3000000" StrokeThickness="0"
                            StrokeShape="RoundRectangle 10" Padding="4"
                            HorizontalOptions="End" VerticalOptions="End"
                            Margin="4" InputTransparent="True">
                        <Label Text="🔍" FontSize="14" TextColor="White"
                               HorizontalOptions="Center" VerticalOptions="Center"
                               InputTransparent="True" />
                    </Border>
                </Grid>'''


def plan(root):
    changes = {}
    for name, old, new in [
        ('ViewModels/MainViewModel.cs', ANCHOR, MAIN + ANCHOR),
        ('ViewModels/TransactionEditViewModel.cs', ANCHOR, EDIT + ANCHOR),
        ('ViewModels/ITransactionFormViewModel.cs', '    IAsyncRelayCommand RecognizeReceiptWithOcrCommand { get; }', '    IAsyncRelayCommand PreviewReceiptCommand { get; }\n    IAsyncRelayCommand RecognizeReceiptWithOcrCommand { get; }'),
        ('Controls/TransactionFormView.xaml', OLD_IMAGE, NEW_IMAGE),
    ]:
        path = root / 'AFi' / name
        raw = path.read_bytes()
        bom = raw.startswith(b'\xef\xbb\xbf')
        text = raw.decode('utf-8-sig')
        newline = '\r\n' if '\r\n' in text else '\n'
        text = text.replace('\r\n', '\n')
        if 'PreviewReceiptCommand' in text or 'PreviewReceiptAsync(' in text:
            raise ValueError(f'Preview already present: {path}')
        if name.endswith('ViewModel.cs') and not name.startswith('ViewModels/I'):
            if 'TryGetPurchaseDate' not in text or '_qrCodeService' in text:
                raise ValueError(f'Expected OCR-only version with purchase date: {path}')
        updated = replace_once(text, old, new)
        if name.endswith('.xaml'):
            ET.fromstring(updated)
        data = updated.replace('\n', newline).encode('utf-8-sig' if bom else 'utf-8')
        changes[path] = (raw, data)
    return changes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--apply', action='store_true')
    args = parser.parse_args()
    try:
        changes = plan(Path.cwd())
        for path in changes:
            print('EDIT', path.relative_to(Path.cwd()))
        if not args.apply:
            print('Dry run: 4 edits; no changes written.')
            return 0
        written = []
        try:
            for path, (original, updated) in changes.items():
                if path.read_bytes() != original:
                    raise ValueError(f'File changed during update: {path}')
                written.append(path)
                path.write_bytes(updated)
        except Exception:
            for path in reversed(written):
                path.write_bytes(changes[path][0])
            raise
        print('Applied: 4 edits.')
        return 0
    except (OSError, ValueError, ET.ParseError) as exc:
        print(f'Update stopped: {exc}', file=sys.stderr)
        return 1


if __name__ == '__main__':
    sys.exit(main())
