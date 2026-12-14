using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class FallbackGuardTests
{
    private static OcrRow[] Rows(params string[] lines) => lines.Select(line => new OcrRow
    {
        Blocks = [new OcrBlock { Text = line, Confidence = 1, BoundingBox = [] }]
    }).ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void MakeFallbackItem_RejectsInvalidAmount(double amount) =>
        Assert.Empty(FallbackGuard.MakeFallbackItem(amount));

    [Fact]
    public void MakeFallbackItem_RejectsMissingAmount() =>
        Assert.Empty(FallbackGuard.MakeFallbackItem(null));

    [Theory]
    [InlineData(100)]
    [InlineData(0.25)]
    [InlineData(123.456)]
    public void MakeFallbackItem_PreservesAmount(double amount)
    {
        var item = Assert.Single(FallbackGuard.MakeFallbackItem(amount));
        Assert.Equal("Чек", item.Name);
        Assert.Equal("Чек", item.NameRaw);
        Assert.Equal(1d, item.Quantity);
        Assert.Equal(amount, item.Price);
        Assert.Equal(amount, item.Total);
        Assert.Null(item.AdditionalFields);
    }

    [Theory]
    [InlineData(ReceiptType.Products, true)]
    [InlineData(ReceiptType.Unknown, true)]
    [InlineData(ReceiptType.Tickets, true)]
    [InlineData(ReceiptType.Pharmacy, true)]
    [InlineData(ReceiptType.Fastfood, true)]
    [InlineData(ReceiptType.Terminal, false)]
    [InlineData(ReceiptType.Transfer, false)]
    [InlineData(ReceiptType.Form, false)]
    public void CanUseFallback_ChecksType(ReceiptType type, bool expected) =>
        Assert.Equal(expected, FallbackGuard.CanUseFallback(Rows("ИТОГ 100.00"), type));

    [Theory]
    [InlineData("БИЛЕТ НА АВТОБУС")]
    [InlineData("билет на автобус")]
    public void CanUseFallback_RejectsBusTicket(string line) =>
        Assert.False(FallbackGuard.CanUseFallback(Rows(line), ReceiptType.Tickets));

    [Fact]
    public void CanUseFallback_RejectsRefund() =>
        Assert.False(FallbackGuard.CanUseFallback(Rows("ВОЗВРАТ ПРИХОДА"), ReceiptType.Products));

    [Theory]
    [InlineData("ИТОГ 100.00")]
    [InlineData("ИТОГ 100,00")]
    public void TryCreate_AcceptsPositiveTotal(string line) =>
        Assert.Equal(100d, Assert.Single(FallbackGuard.TryCreate(Rows(line), ReceiptType.Products)).Total);

    [Theory]
    [InlineData("ИТОГ 0.00")]
    [InlineData("ИТОГ -100.00")]
    [InlineData("КАССОВЫЙ ЧЕК")]
    public void TryCreate_RejectsInvalidOrMissingTotal(string line) =>
        Assert.Empty(FallbackGuard.TryCreate(Rows(line), ReceiptType.Products));

    [Fact]
    public void TryCreate_RejectsConflictingTotals() =>
        Assert.Empty(FallbackGuard.TryCreate(Rows("ИТОГ 100.00", "ИТОГО 200.00"), ReceiptType.Products));

    [Theory]
    [InlineData("БЕЗНАЛИЧНЫМИ 90.00")]
    [InlineData("БЕЗНАЛИЧНЫМИ -100.00")]
    public void TryCreate_RejectsPaymentConflict(string payment) =>
        Assert.Empty(FallbackGuard.TryCreate(Rows("ИТОГ 100.00", payment), ReceiptType.Products));

    [Fact]
    public void TryCreate_AcceptsMixedPayment() =>
        Assert.Equal(100d, Assert.Single(FallbackGuard.TryCreate(
            Rows("ИТОГ 100.00", "НАЛИЧНЫМИ 30.00", "БЕЗНАЛИЧНЫМИ 70.00"), ReceiptType.Products)).Total);

    [Fact]
    public void TryCreate_RejectsDuplicatePayment() =>
        Assert.Empty(FallbackGuard.TryCreate(Rows("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ 100.00",
            "БЕЗНАЛИЧНЫМИ 100.00"), ReceiptType.Products));

    [Theory]
    [InlineData(ReceiptType.Terminal)]
    [InlineData(ReceiptType.Transfer)]
    [InlineData(ReceiptType.Form)]
    public void TryCreate_RejectsSpecializedTypes(ReceiptType type) =>
        Assert.Empty(FallbackGuard.TryCreate(Rows("ИТОГ 100.00"), type));
}
