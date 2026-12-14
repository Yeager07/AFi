using System.Text.Json.Serialization;

namespace AFi.ReceiptParsing.Models;

/// <summary>Внешний OCR-блок. Геометрическая валидация выполняется отдельно.</summary>
public sealed class OcrBlock
{
    [JsonPropertyName("text")]
    public required string Text { get; init; }

    [JsonPropertyName("confidence")]
    public required double Confidence { get; init; }

    [JsonPropertyName("bbox")]
    public required OcrPoint[] BoundingBox { get; init; }

    // Типы исходных JSON-чисел: по два бита (X, Y) на вершину.
    // Python считает целочисленные произведения точно. Для блоков,
    // созданных непосредственно в C#, координаты имеют семантику double.
    [JsonIgnore]
    internal byte IntegerCoordinateMask { get; init; }

    [JsonIgnore] internal string? TextRaw { get; init; }
    [JsonIgnore] internal bool HeaderRecovered { get; init; }
    [JsonIgnore] internal bool NameRecovered { get; init; }
    [JsonIgnore] internal string? PurchaseNameRaw { get; init; }
    [JsonIgnore] internal bool MarkerRecovered { get; init; }
    [JsonIgnore] internal double? ConfirmedTotal { get; init; }
    // Логическая координата второго токена в объединённом блоке количество/цена.
    // BoundingBox остаётся исходным; это поле не является внешним OCR-вводом.
    [JsonIgnore] internal double? LogicalXMin { get; init; }
    [JsonIgnore] internal IReadOnlyList<OcrBlock>? WeakTableCandidates { get; init; }
    [JsonIgnore] internal DiscountConfirmation? DiscountConfirmation { get; init; }
    [JsonIgnore] internal IReadOnlyList<ReceiptItem>? OrderFormItems { get; init; }

    internal OcrBlock CopyForProcessing(string? text = null, double? logicalX = null,
        IReadOnlyList<OcrBlock>? weakTableCandidates = null,
        DiscountConfirmation? discountConfirmation = null, IReadOnlyList<ReceiptItem>? orderFormItems = null) => new()
    {
        Text = text ?? Text, Confidence = Confidence, BoundingBox = (OcrPoint[])BoundingBox.Clone(),
        IntegerCoordinateMask = IntegerCoordinateMask, TextRaw = TextRaw, HeaderRecovered = HeaderRecovered,
        NameRecovered = NameRecovered, PurchaseNameRaw = PurchaseNameRaw, MarkerRecovered = MarkerRecovered,
        ConfirmedTotal = ConfirmedTotal, LogicalXMin = logicalX ?? LogicalXMin,
        WeakTableCandidates = weakTableCandidates ?? WeakTableCandidates,
        DiscountConfirmation = discountConfirmation ?? DiscountConfirmation, OrderFormItems = orderFormItems ?? OrderFormItems
    };
}

// Соответствует Python {'item': item, 'source': net['text']}.
internal sealed record DiscountConfirmation(ReceiptItem Item, string Source);
