using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class ReceiptFinancialPipelineTests
{
    private static IReadOnlyList<OcrRow> Rows(params string[] lines) => lines.Select((line, i) => new OcrRow
    {
        Blocks = [new OcrBlock
        {
            Text = line, Confidence = 1,
            BoundingBox = [new(0, i * 20), new(200, i * 20),
                new(200, i * 20 + 10), new(0, i * 20 + 10)]
        }]
    }).ToArray();

    private static IReadOnlyList<OcrRow> Receipt(params string[] lines) =>
        Rows(["КАССОВЫЙ ЧЕК", "ПРИХОД", "НАИМЕНОВАНИЕ", .. lines]);

    [Theory]
    [InlineData("ИТОГ -100.00")]
    [InlineData("ИТОГ 0.00")]
    [InlineData("ИТОГ 100.00 200.00")]
    public void InvalidOrZeroTotalDoesNotCreateFallback(string line)
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Receipt(line)));
    }

    [Theory]
    [InlineData("МОЛОКО -1ШТ. X 100.00 100.00")]
    [InlineData("МОЛОКО 0ШТ. X 100.00 0.00")]
    [InlineData("МОЛОКО 1ШТ. X −100.00 100.00")]
    [InlineData("МОЛОКО 1ШТ. X 100.00 -100.00")]
    [InlineData("МОЛОКО -100.00")]
    public void InvalidPurchaseDoesNotCreateFallback(string line)
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Receipt(line, "ИТОГ 100.00")));
    }

    [Theory]
    [InlineData("БЕЗНАЛИЧНЫМИ 200.00")]
    [InlineData("БЕЗНАЛИЧНЫМИ -100.00")]
    [InlineData("НАЛИЧНЫМИ 90.00")]
    public void PaymentConflictRejectsFallback(string payment)
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Receipt("ИТОГ 100.00", payment)));
    }

    [Theory]
    [InlineData("БЕЗНАЛИЧНЫМИ 200.00")]
    [InlineData("БЕЗНАЛИЧНЫМИ -100.00")]
    [InlineData("НАЛИЧНЫМИ 90.00")]
    public void PaymentConflictRejectsRecognizedItem(string payment)
    {
        var rows = Receipt("МОЛОКО 1ШТ. X 100.00 100.00", "ИТОГ 100.00", payment);
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
    }

    [Fact]
    public void ConflictingTotalsRejectFallback() => Assert.Empty(
        ReceiptParsingPipeline.ParseStructuredItems(Receipt("ИТОГ 100.00", "ИТОГО 200.00")));

    [Fact]
    public void DuplicatePaymentsRejectFallback() => Assert.Empty(
        ReceiptParsingPipeline.ParseStructuredItems(Receipt("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ 100.00", "БЕЗНАЛИЧНЫМИ 100.00")));

    [Fact]
    public void EmptyInputReturnsEmpty() => Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems([]));

    [Fact]
    public void RejectedReceiptReturnsEmpty() => Assert.Empty(
        ReceiptParsingPipeline.ParseStructuredItems(Rows("КАССОВЫЙ ЧЕК", "ВОЗВРАТ ПРИХОДА", "ИТОГ 100.00")));

    [Fact]
    public void ValidFallbackIsCreatedOnlyByStructuredPipeline()
    {
        var rows = Receipt("ИТОГ 100.00");
        Assert.Empty(ReceiptParsingPipeline.ParseCandidates(rows));
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows));
        Assert.Equal("Чек", item.Name);
        Assert.Equal(1d, item.Quantity);
        Assert.Equal(100d, item.Price);
        Assert.Equal(100d, item.Total);
    }

    [Fact]
    public void MixedPaymentAllowsFallback()
    {
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(
            Receipt("ИТОГ 100.00", "НАЛИЧНЫМИ 30.00", "БЕЗНАЛИЧНЫМИ 70.00")));
        Assert.Equal("Чек", item.Name);
        Assert.Equal(100d, item.Total);
    }

    [Fact]
    public void PositiveItemWithZeroReceiptTotalIsRejected() => Assert.Empty(
        ReceiptParsingPipeline.ParseStructuredItems(Receipt("МОЛОКО 1ШТ. X 100.00 100.00", "ИТОГ 0.00")));

    [Fact]
    public void FreeGiftIsPreserved()
    {
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(
            Receipt("ПОДАРОК 1ШТ. X 0.00 0.00", "ИТОГ 0.00")));
        Assert.NotEqual("Чек", item.Name);
        Assert.Equal(0d, item.Price);
        Assert.Equal(0d, item.Total);
    }

    [Fact]
    public void RepeatedItemsAreAggregated()
    {
        var rows = Receipt("МОЛОКО 1ШТ. X 100.00 100.00", "МОЛОКО 1ШТ. X 100.00 100.00", "ИТОГ 200.00");
        Assert.Equal(2, ReceiptParsingPipeline.ParseCandidates(rows).Count);
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows));
        Assert.NotEqual("Чек", item.Name);
        Assert.Equal(2d, item.Quantity);
        Assert.Equal(100d, item.Price);
        Assert.Equal(200d, item.Total);
    }

    [Fact]
    public void DifferentPricesAreNotAggregated()
    {
        var rows = Receipt("МОЛОКО 1ШТ. X 100.00 100.00", "МОЛОКО 1ШТ. X 110.00 110.00", "ИТОГ 210.00");
        var items = ReceiptParsingPipeline.ParseStructuredItems(rows);
        Assert.Equal(2, items.Count);
        Assert.Equal(new[] {100d, 110d}, items.Select(i => i.Price).ToArray());
    }
}
