using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class ItemAggregatorTests
{
    private static ReceiptItem Item(string name = "Товар", double price = 100,
        double quantity = 1, double total = 100, double? raw = null,
        string? nameRaw = null, Dictionary<string, JsonElement>? fields = null)
    {
        if (raw.HasValue)
        {
            fields ??= new Dictionary<string, JsonElement>();
            fields["total_raw"] = JsonSerializer.SerializeToElement(raw.Value);
        }
        return new ReceiptItem
        {
            Name = name, NameRaw = nameRaw ?? name, Price = price,
            Quantity = quantity, Total = total, AdditionalFields = fields
        };
    }

    [Fact]
    public void EmptyInput_ReturnsEmpty() =>
        Assert.Empty(ItemAggregator.AggregateDuplicates(Array.Empty<ReceiptItem>()));

    [Theory]
    [InlineData("Товар", "товар")]
    [InlineData(" Товар ", "ТОВАР")]
    [InlineData("\u001cТовар\u001f", "товар")]
    [InlineData("\u00a0Товар\u00a0", "товар")]
    [InlineData("straße", "STRASSE")]
    public void EquivalentNames_Merge(string first, string second)
    {
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[]
        {
            Item(first, nameRaw: "Исходное имя"), Item(second, quantity: 2, total: 200)
        }));
        Assert.Equal(first, result.Name);
        Assert.Equal("Исходное имя", result.NameRaw);
        Assert.Equal(3d, result.Quantity);
        Assert.Equal(300d, result.Total);
    }

    [Theory]
    [InlineData(100.001, 100.004, true)]
    [InlineData(100.004, 100.006, false)]
    [InlineData(2.675, 2.67, true)]
    [InlineData(2.675, 2.68, false)]
    [InlineData(100, 101, false)]
    public void RoundedPrice_DeterminesKey(double first, double second, bool merge)
    {
        var result = ItemAggregator.AggregateDuplicates(new[] { Item(price: first), Item(price: second) });
        Assert.Equal(merge ? 1 : 2, result.Count);
        Assert.Equal(first, result[0].Price);
    }

    [Fact]
    public void DifferentNamesAndInternalSpaces_AreNotMerged()
    {
        Assert.Equal(3, ItemAggregator.AggregateDuplicates(new[]
        {
            Item("Товар А"), Item("Товар Б"), Item("Товар  А")
        }).Count);
    }

    [Fact]
    public void FirstOccurrenceOrder_IsPreserved()
    {
        var result = ItemAggregator.AggregateDuplicates(new[]
        {
            Item("Б"), Item("А"), Item("б"), Item("В"), Item("А")
        });
        Assert.Equal(new[] { "Б", "А", "В" }, result.Select(x => x.Name));
        Assert.Equal(new[] { 200d, 200d, 100d }, result.Select(x => x.Total));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData(90d, null, 190d)]
    [InlineData(null, 80d, 180d)]
    [InlineData(90d, 80d, 170d)]
    [InlineData(0d, 80d, 80d)]
    [InlineData(1.005, 1.67, 2.67)]
    public void RawTotals_UseExistingValueOrCurrentTotal(double? first, double? second, double? expected)
    {
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[] { Item(raw: first), Item(raw: second) }));
        Assert.Equal(200d, result.Total);
        if (expected.HasValue)
            Assert.Equal(expected.Value, result.AdditionalFields!["total_raw"].GetDouble());
        else
            Assert.False(result.AdditionalFields?.ContainsKey("total_raw") ?? false);
    }

    [Fact]
    public void RawTotalIntroducedLate_UsesPreviouslyAccumulatedTotal()
    {
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[] { Item(), Item(), Item(raw: 80), Item() }));
        Assert.Equal(380d, result.AdditionalFields!["total_raw"].GetDouble());
        Assert.Equal(400d, result.Total);
    }

    [Fact]
    public void QuantityAndTotal_AreNotRounded()
    {
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[]
        {
            Item(quantity: 0.1, total: 0.1), Item(quantity: 0.2, total: 0.2)
        }));
        Assert.Equal(0.1 + 0.2, result.Quantity);
        Assert.Equal(0.1 + 0.2, result.Total);
    }

    [Fact]
    public void AdditionalFields_ArePreservedFromFirstItemOnly()
    {
        var first = Item(fields: new Dictionary<string, JsonElement>
        {
            ["price_inferred"] = JsonSerializer.SerializeToElement(false),
            ["ocr_price_tokens"] = JsonSerializer.SerializeToElement(new[] { "100.00" }),
            ["extra"] = JsonSerializer.SerializeToElement<string?>(null)
        });
        var second = Item(fields: new Dictionary<string, JsonElement>
        {
            ["price_inferred"] = JsonSerializer.SerializeToElement(true),
            ["discount"] = JsonSerializer.SerializeToElement(10)
        });
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[] { first, second }));
        Assert.False(result.AdditionalFields!["price_inferred"].GetBoolean());
        Assert.Equal("100.00", result.AdditionalFields["ocr_price_tokens"][0].GetString());
        Assert.Equal(JsonValueKind.Null, result.AdditionalFields["extra"].ValueKind);
        Assert.False(result.AdditionalFields.ContainsKey("discount"));
    }

    [Fact]
    public void InputItemsAndFields_AreNotModified()
    {
        var first = Item(raw: 90);
        var second = Item(raw: 80);
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[] { first, second }));
        Assert.NotSame(first, result);
        Assert.NotSame(first.AdditionalFields, result.AdditionalFields);
        Assert.Equal(90d, first.AdditionalFields!["total_raw"].GetDouble());
        Assert.Equal(80d, second.AdditionalFields!["total_raw"].GetDouble());
        Assert.Equal(100d, first.Total);
        Assert.Equal(1d, first.Quantity);
    }

    [Fact]
    public void SingleItem_PreservesUnroundedRawValueAndCopiesFields()
    {
        var input = Item(raw: 90.123);
        var result = Assert.Single(ItemAggregator.AggregateDuplicates(new[] { input }));
        Assert.Equal(90.123, result.AdditionalFields!["total_raw"].GetDouble());
        Assert.NotSame(input, result);
        Assert.NotSame(input.AdditionalFields, result.AdditionalFields);
    }
}
