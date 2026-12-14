using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class PurchaseFinancialGuardTests
{
    private static OcrRow[] Rows(params string[] lines) => lines.Select(line => new OcrRow
    {
        Blocks = new[] { new OcrBlock { Text = line, Confidence = 1, BoundingBox = Array.Empty<OcrPoint>() } }
    }).ToArray();

    [Theory]
    [InlineData("МОЛОКО -1ШТ. X 100.00 100.00")]
    [InlineData("МОЛОКО 0ШТ. X 100.00 0.00")]
    [InlineData("МОЛОКО 1ШТ. X −100.00 100.00")]
    [InlineData("МОЛОКО 1ШТ. X 100.00 -100.00")]
    [InlineData("МОЛОКО -100.00")]
    [InlineData("МОЛОКО 1ШТ. X –100.00 100.00")]
    [InlineData("МОЛОКО 0.000КГ X 100.00 0.00")]
    [InlineData("Капучино 100.00*-1WT. =100.00")]
    [InlineData("Капучино -100.00*1WT. =100.00")]
    [InlineData("Капучино 100.00*0WT. =0.00")]
    public void RejectsInvalidProductValues(string line) =>
        Assert.True(PurchaseFinancialGuard.HasInvalidPurchaseValues(
            Rows("НАИМЕНОВАНИЕ", line, "ИТОГ 100.00"), ReceiptType.Products));

    [Theory]
    [InlineData("МОЛОКО 1ШТ. X 100.00 100.00")]
    [InlineData("ЯБЛОКИ 0.321КГ X 749.00 240.43")]
    [InlineData("ПОДАРОК 1ШТ. X 0.00 0.00")]
    [InlineData("МИНИ-КЕКС 1ШТ. X 100.00 90.00")]
    [InlineData("ТОВАР А-123 1ШТ. X 100.00 100.00")]
    [InlineData("МОЛОКО 1.000ШТ. X 0.25 0.25")]
    [InlineData("МОЛОКО 0.321КГ X 100.00 32.10")]
    public void AcceptsValidProductValues(string line) =>
        Assert.False(PurchaseFinancialGuard.HasInvalidPurchaseValues(
            Rows("НАИМЕНОВАНИЕ", line, "ИТОГ 100.00"), ReceiptType.Products));

    [Theory]
    [InlineData(ReceiptType.Pharmacy, "-1 * 100.00", true)]
    [InlineData(ReceiptType.Pharmacy, "0 * 100.00", true)]
    [InlineData(ReceiptType.Pharmacy, "1 * −100.00", true)]
    [InlineData(ReceiptType.Pharmacy, "1 * 100.00 -100.00", true)]
    [InlineData(ReceiptType.Pharmacy, "1 * 100.00 100.00", false)]
    [InlineData(ReceiptType.Tickets, "1. БИЛЕТ -100.00", true)]
    [InlineData(ReceiptType.Tickets, "1. БИЛЕТ 100.00", false)]
    [InlineData(ReceiptType.Tickets, "0 * 100.00", true)]
    public void ChecksSpecialFormats(ReceiptType type, string line, bool expected) =>
        Assert.Equal(expected, PurchaseFinancialGuard.HasInvalidPurchaseValues(Rows(line), type));

    [Theory]
    [InlineData("Капучино 100.00*1WT. -100.00", false)]
    [InlineData("Капучино 100.00*1WT. =100.00", false)]
    [InlineData("Капучино 100.00*-1WT. -100.00", true)]
    public void ChecksPriceFirstOutsideProductZone(string line, bool expected) =>
        Assert.Equal(expected, PurchaseFinancialGuard.HasInvalidPurchaseValues(Rows(line), ReceiptType.Products));

    [Fact]
    public void IgnoresNegativeAmountBeforeProductZone() =>
        Assert.False(PurchaseFinancialGuard.HasInvalidPurchaseValues(
            Rows("СПРАВОЧНО -100.00", "НАИМЕНОВАНИЕ", "МОЛОКО 100.00"), ReceiptType.Products));

    [Fact]
    public void IgnoresNegativeAmountAfterProductZone() =>
        Assert.False(PurchaseFinancialGuard.HasInvalidPurchaseValues(
            Rows("НАИМЕНОВАНИЕ", "МОЛОКО 100.00", "ИТОГ 100.00", "СКИДКА -10.00"), ReceiptType.Products));

    [Fact]
    public void AcceptsEmptyInput() =>
        Assert.False(PurchaseFinancialGuard.HasInvalidPurchaseValues(Rows(), ReceiptType.Products));
}
