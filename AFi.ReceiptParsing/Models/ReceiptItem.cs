using System.Text.Json;
using System.Text.Json.Serialization;

namespace AFi.ReceiptParsing.Models;

public sealed class ReceiptItem
{
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("name_raw")]
    public required string NameRaw { get; init; }

    [JsonPropertyName("quantity")]
    public required double Quantity { get; init; }

    [JsonPropertyName("price")]
    public required double Price { get; init; }

    [JsonPropertyName("total")]
    public required double Total { get; init; }

    // Сохраняет отсутствие ключа, явный null, тип и точное JSON-значение
    // дополнительных полей результата (total_raw, price_inferred и др.).
    // Не используется для приёма служебных признаков из входных OCR-блоков.
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalFields { get; init; }
}
