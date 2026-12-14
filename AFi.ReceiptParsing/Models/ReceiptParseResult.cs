using System.Text.Json.Serialization;

namespace AFi.ReceiptParsing.Models;

public sealed class ReceiptParseResult
{
    [JsonPropertyName("receipt_type")]
    public required ReceiptType ReceiptType { get; init; }

    [JsonPropertyName("receipt_total")]
    public required double? ReceiptTotal { get; init; }

    [JsonPropertyName("total")]
    public required double Total { get; init; }

    [JsonPropertyName("items")]
    public required IReadOnlyList<ReceiptItem> Items { get; init; }

    // Локальная ISO-дата, с временем при наличии; без преобразования часового пояса.
    [JsonPropertyName("receipt_datetime")]
    public required string? ReceiptDateTime { get; init; }
}
