namespace AFi.ReceiptParsing.Models;

// Внутренний контракт группировки. Служебные признаки добавляются на этапе 9.4.
internal sealed class OcrRow
{
    public required IReadOnlyList<OcrBlock> Blocks { get; init; }
}
