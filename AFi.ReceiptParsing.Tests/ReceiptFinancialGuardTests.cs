using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class ReceiptFinancialGuardTests
{
    private static OcrRow[] Rows(params string[] lines) => lines.Select((line, i) => new OcrRow
    {
        Blocks = [new OcrBlock { Text = line, Confidence = 1,
            BoundingBox = [new(0, i * 20), new(200, i * 20), new(200, i * 20 + 10), new(0, i * 20 + 10)] }]
    }).ToArray();

    private static ReceiptItem Item(double total = 100, Dictionary<string, JsonElement>? extra = null) => new()
    { Name = "МОЛОКО", NameRaw = "МОЛОКО", Quantity = 1, Price = total, Total = total, AdditionalFields = extra };

    [Theory]
    [InlineData("ИТОГ -100.00")]
    [InlineData("ИТОГ −100.00")]
    [InlineData("ИТОГ 100.00 200.00")]
    [InlineData("МОЛОКО -1ШТ. X 100.00 100.00")]
    [InlineData("МОЛОКО 0ШТ. X 100.00 0.00")]
    public void InputRejectsInvalidRows(string line) => Assert.False(ReceiptFinancialGuard.AllowsInput(
        Rows("КАССОВЫЙ ЧЕК", "ПРИХОД", "НАИМЕНОВАНИЕ", line), ReceiptType.Products));

    [Fact]
    public void InputRejectsConflictingTotals() => Assert.False(ReceiptFinancialGuard.AllowsInput(
        Rows("ИТОГ 100.00", "ИТОГО 200.00"), ReceiptType.Products));

    [Theory]
    [InlineData(ReceiptType.Products)]
    [InlineData(ReceiptType.Pharmacy)]
    [InlineData(ReceiptType.Fastfood)]
    [InlineData(ReceiptType.Tickets)]
    [InlineData(ReceiptType.Unknown)]
    public void InputChecksRetailAndUnknown(ReceiptType type) => Assert.False(
        ReceiptFinancialGuard.AllowsInput(Rows("ИТОГ -100.00"), type));

    [Theory]
    [InlineData(ReceiptType.Form)]
    [InlineData(ReceiptType.Transfer)]
    [InlineData(ReceiptType.Terminal)]
    public void InputSkipsOtherTypes(ReceiptType type) => Assert.True(
        ReceiptFinancialGuard.AllowsInput(Rows("ИТОГ -100.00"), type));

    [Fact]
    public void InputAcceptsRepeatedEqualTotals() => Assert.True(ReceiptFinancialGuard.AllowsInput(
        Rows("ИТОГ 100.00", "ИТОГО 100.00"), ReceiptType.Products));

    [Theory]
    [InlineData("БЕЗНАЛИЧНЫМИ 100.00", true)]
    [InlineData("БЕЗНАЛИЧНЫМИ 200.00", false)]
    [InlineData("БЕЗНАЛИЧНЫМИ -100.00", false)]
    [InlineData("СДАЧА 400.00", true)]
    public void CandidatesCheckPayment(string payment, bool expected) => Assert.Equal(expected,
        ReceiptFinancialGuard.AllowsCandidates(Rows("ИТОГ 100.00", payment), ReceiptType.Products, [Item()]));

    [Theory]
    [InlineData("70.00", true)]
    [InlineData("80.00", false)]
    public void CandidatesCheckMixedPayment(string cashless, bool expected) => Assert.Equal(expected,
        ReceiptFinancialGuard.AllowsCandidates(Rows("ИТОГ 100.00", "НАЛИЧНЫМИ 30.00", "БЕЗНАЛИЧНЫМИ " + cashless), ReceiptType.Products, [Item()]));

    [Fact]
    public void CandidatesRejectDuplicatePayment() => Assert.False(ReceiptFinancialGuard.AllowsCandidates(
        Rows("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ 100.00", "БЕЗНАЛИЧНЫМИ 100.00"), ReceiptType.Products, [Item()]));

    [Fact]
    public void CandidatesRejectPositiveItemWithZeroTotal() => Assert.False(ReceiptFinancialGuard.AllowsCandidates(
        Rows("ИТОГ 0.00"), ReceiptType.Products, [Item()]));

    [Fact]
    public void CandidatesAcceptGift() => Assert.True(ReceiptFinancialGuard.AllowsCandidates(
        Rows("ИТОГ 0.00"), ReceiptType.Products, [Item(0)]));

    [Fact]
    public void CandidatesAcceptEmpty() => Assert.True(ReceiptFinancialGuard.AllowsCandidates([], ReceiptType.Products, []));

    [Fact]
    public void CandidatesRejectInvalidItem() => Assert.False(ReceiptFinancialGuard.AllowsCandidates([], ReceiptType.Products, [Item(-1)]));

    [Fact]
    public void CandidatesDoNotEnforceItemSum() => Assert.True(ReceiptFinancialGuard.AllowsCandidates(
        Rows("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ 100.00"), ReceiptType.Products, [Item(90)]));

    [Fact]
    public void PaymentRawAloneDoesNotAuthorizeException() => Assert.False(ReceiptFinancialGuard.AllowsCandidates(
        Rows("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ 200.00"), ReceiptType.Products,
        [Item(extra: new() { ["payment_raw"] = JsonSerializer.SerializeToElement(200) })]));

    [Fact]
    public void SameItemsComparesValues() => Assert.True(ReceiptFinancialGuard.SameItems([Item()], [Item()]));

    [Fact]
    public void SameItemsRejectsDifferentValues() => Assert.False(ReceiptFinancialGuard.SameItems([Item()], [Item(90)]));

    [Fact]
    public void SameItemsComparesExtraFields() => Assert.True(ReceiptFinancialGuard.SameItems(
        [Item(extra: new() { ["payment_raw"] = JsonSerializer.SerializeToElement(90) })],
        [Item(extra: new() { ["payment_raw"] = JsonSerializer.SerializeToElement(90) })]));

    [Fact]
    public void SameItemsRejectsMissingExtraField() => Assert.False(ReceiptFinancialGuard.SameItems(
        [Item(extra: new() { ["payment_raw"] = JsonSerializer.SerializeToElement(90) })], [Item()]));
}
