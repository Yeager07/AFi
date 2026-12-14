using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Параметры QUAD-преобразования без обработки пикселей.</summary>
internal sealed record DateCropPlan(
    IReadOnlyList<OcrPoint> Quad, int Width, int Height, int Border)
{
    public int OutputWidth => Width + 2 * Border;
    public int OutputHeight => Height + 2 * Border;
}
