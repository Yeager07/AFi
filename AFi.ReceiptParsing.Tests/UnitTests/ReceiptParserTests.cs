using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static IReceiptParser CreateParser() => new ReceiptParser();

    private static OcrBlock[] Blocks(params string[] lines) => lines.Select((text, i) => new OcrBlock
    {
        Text = text,
        Confidence = .95,
        BoundingBox = [new(20, 20 + i * 30), new(220, 20 + i * 30),
            new(220, 40 + i * 30), new(20, 40 + i * 30)]
    }).ToArray();

    [Fact]
    public void EmptyInputReturnsEmptyResult()
    {
        var result = CreateParser().Parse([], Today);
        Assert.Equal(ReceiptType.Unknown, result.ReceiptType);
        Assert.Empty(result.Items);
        Assert.Equal(0d, result.Total);
        Assert.Null(result.ReceiptTotal);
        Assert.Null(result.ReceiptDateTime);
    }

    [Fact]
    public void NullInputThrows()
    {
        Assert.Throws<ArgumentNullException>(() => CreateParser().Parse(null!, Today));
    }

    [Fact]
    public void InvalidBlocksAreSkipped()
    {
        var invalid = new OcrBlock { Text = "ИТОГ 100.00", Confidence = double.NaN, BoundingBox = [] };
        var result = CreateParser().Parse([invalid, null!], Today);
        Assert.Equal(ReceiptType.Unknown, result.ReceiptType);
        Assert.Empty(result.Items);
        Assert.Null(result.ReceiptTotal);
    }

    [Fact]
    public void PositiveTotalCanProduceFallbackItem()
    {
        var result = CreateParser().Parse(Blocks("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 100.00"), Today);
        Assert.Equal(ReceiptType.Products, result.ReceiptType);
        Assert.Equal(100d, result.ReceiptTotal);
        Assert.Equal(100d, result.Total);
        var item = Assert.Single(result.Items);
        Assert.Equal("Чек", item.Name);
        Assert.Equal(1d, item.Quantity);
        Assert.Equal(100d, item.Price);
        Assert.Equal(100d, item.Total);
    }

    [Fact]
    public void PaymentConflictDoesNotBecomeExpenseButPreservesReceiptTotalAndDate()
    {
        var result = CreateParser().Parse(Blocks("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 100.00",
            "БЕЗНАЛИЧНЫМИ 90.00", "Дата: 07.12.26 18:45"), Today);
        Assert.Empty(result.Items);
        Assert.Equal(0d, result.Total);
        Assert.Equal(100d, result.ReceiptTotal);
        Assert.Equal("2026-12-07T18:45", result.ReceiptDateTime);
    }

    [Theory]
    [InlineData("Дата: 07.12.26 18:45", "2026-12-07T18:45")]
    [InlineData("Дата: 07.12.26", "2026-12-07")]
    [InlineData("Дата: 14.12.26", null)]
    [InlineData("Дата: 31.02.26", null)]
    public void DateUsesExplicitCalendar(string line, string? expected)
    {
        var result = CreateParser().Parse(Blocks("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 100.00", line), Today);
        Assert.Equal(expected, result.ReceiptDateTime);
    }

    [Fact]
    public void RetryIsNotPartOfPrimaryParse()
    {
        var result = CreateParser().Parse(Blocks("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 100.00",
            "РН ККТ 0000000000000001", "08.13.26 23:14"), Today);
        Assert.Null(result.ReceiptDateTime);
        Assert.Equal(100d, result.Total);
    }

    [Fact]
    public void RepeatCallsAreIndependentAndPreserveInput()
    {
        var parser = CreateParser();
        var blocks = Blocks("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 100.00", "Дата: 07.12.26 18:45");
        var options = ReceiptJson.CreateOptions();
        string before = JsonSerializer.Serialize(blocks, options);
        var first = parser.Parse(blocks, Today);
        var empty = parser.Parse([], Today);
        var second = parser.Parse(blocks, Today);
        Assert.Empty(empty.Items);
        Assert.Equal(before, JsonSerializer.Serialize(blocks, options));
        Assert.True(JsonParity.EqualsJson(JsonSerializer.Serialize(first, options), JsonSerializer.Serialize(second, options)));
        Assert.NotSame(first, second);
    }

    [Fact]
    public void PublicResultUsesExistingJsonContract()
    {
        var result = CreateParser().Parse(Blocks("ИТОГ 100.00"), Today);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result, ReceiptJson.CreateOptions()));
        var root = doc.RootElement;
        Assert.Equal(5, root.EnumerateObject().Count());
        Assert.Equal("products", root.GetProperty("receipt_type").GetString());
        Assert.Equal(100d, root.GetProperty("receipt_total").GetDouble());
        Assert.Equal(100d, root.GetProperty("total").GetDouble());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("items").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("receipt_datetime").ValueKind);
    }
}
