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
}
