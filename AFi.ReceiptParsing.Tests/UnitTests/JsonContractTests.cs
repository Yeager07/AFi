using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class JsonContractTests
{
    private static readonly JsonSerializerOptions Options = ReceiptJson.CreateOptions();

    [Theory]
    [InlineData("products", ReceiptType.Products)]
    [InlineData("tickets", ReceiptType.Tickets)]
    [InlineData("pharmacy", ReceiptType.Pharmacy)]
    [InlineData("fastfood", ReceiptType.Fastfood)]
    [InlineData("form", ReceiptType.Form)]
    [InlineData("terminal", ReceiptType.Terminal)]
    [InlineData("transfer", ReceiptType.Transfer)]
    [InlineData("unknown", ReceiptType.Unknown)]
    public void ReceiptTypeUsesWireNames(string name, ReceiptType type)
    {
        Assert.Equal($"\"{name}\"", JsonSerializer.Serialize(type, Options));
        Assert.Equal(type, JsonSerializer.Deserialize<ReceiptType>($"\"{name}\"", Options));
    }

    [Fact]
    public void EnumDoesNotAcceptNumbers() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ReceiptType>("1", Options));

    [Fact]
    public void BoundingBoxUsesCoordinatePairsAndPreservesOrder()
    {
        const string json = """{"text":"Тест","confidence":0.91,"bbox":[[1,2],[9,2],[9,7],[1,7]]}""";
        var block = JsonSerializer.Deserialize<OcrBlock>(json, Options)!;
        Assert.Equal(new OcrPoint(9, 7), block.BoundingBox[2]);
        Assert.True(JsonParity.EqualsJson(json, JsonSerializer.Serialize(block, Options)));
    }

    [Theory]
    [InlineData("[1]")]
    [InlineData("[1,2,3]")]
    [InlineData("[true,2]")]
    [InlineData("[\"1\",2]")]
    public void InvalidCoordinatePairsAreNotCoerced(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<OcrPoint>(json, Options));

    [Fact]
    public void ExternalBlockDoesNotRetainInternalRecoveryFields()
    {
        const string json = """{"text":"Тест","confidence":0.91,"bbox":[[1,2],[9,2],[9,7],[1,7]],"confirmed_total":99}""";
        var block = JsonSerializer.Deserialize<OcrBlock>(json, Options)!;
        using var output = JsonDocument.Parse(JsonSerializer.Serialize(block, Options));
        Assert.False(output.RootElement.TryGetProperty("confirmed_total", out _));
    }

    [Fact]
    public void OptionalFieldsPreservePresenceAndTypes()
    {
        const string json = """{"name":"Тест","name_raw":"Teст","quantity":0.954,"price":339.99,"total":324.35,"total_raw":null,"price_inferred":false,"ocr_price_tokens":["1","2"],"price_raw":0}""";
        var item = JsonSerializer.Deserialize<ReceiptItem>(json, Options)!;
        Assert.NotNull(item.AdditionalFields);
        Assert.Equal(JsonValueKind.Null, item.AdditionalFields!["total_raw"].ValueKind);
        Assert.False(item.AdditionalFields.ContainsKey("discount"));
        Assert.True(JsonParity.EqualsJson(json, JsonSerializer.Serialize(item, Options)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2026-11-08")]
    [InlineData("2026-11-08T23:14")]
    [InlineData("2026-11-08T23:14:00")]
    public void EmptyItemsAndDatesRoundTrip(string? date)
    {
        var result = new ReceiptParseResult { ReceiptType = ReceiptType.Products, ReceiptTotal = 129.99,
            Total = 0, Items = Array.Empty<ReceiptItem>(), ReceiptDateTime = date };
        var json = JsonSerializer.Serialize(result, Options);
        var restored = JsonSerializer.Deserialize<ReceiptParseResult>(json, Options)!;
        Assert.Equal(date, restored.ReceiptDateTime);
        Assert.Equal(0d, restored.Total);
        Assert.Equal(129.99, restored.ReceiptTotal!.Value);
        Assert.Empty(restored.Items);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.TryGetProperty("receipt_datetime", out _));
    }
}
