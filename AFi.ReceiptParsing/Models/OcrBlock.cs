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
}
