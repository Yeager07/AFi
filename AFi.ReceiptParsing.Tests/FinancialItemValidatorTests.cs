using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests;

public sealed class FinancialItemValidatorTests
{
    private static ReceiptItem CreateItem(double quantity, double price, double total) => new()
    {
        Name = "Товар",
        NameRaw = "Товар",
        Quantity = quantity,
        Price = price,
        Total = total
    };

    [Theory]
    [InlineData(1, 100, 100)]
    [InlineData(2, 100, 200)]
    [InlineData(0.321, 749, 240.43)]
    [InlineData(1, 0.25, 0.25)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 100, 90)]
    [InlineData(1, 100, 0)]
    public void AreValid_AcceptsValidItems(double quantity, double price, double total)
    {
        Assert.True(FinancialItemValidator.AreValid(new[] { CreateItem(quantity, price, total) }));
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(-1, 100, 100)]
    [InlineData(1, -100, 100)]
    [InlineData(1, 100, -100)]
    [InlineData(1, 0, 100)]
    [InlineData(double.NaN, 100, 100)]
    [InlineData(1, double.NaN, 100)]
    [InlineData(1, 100, double.NaN)]
    [InlineData(double.PositiveInfinity, 100, 100)]
    [InlineData(1, double.PositiveInfinity, 100)]
    [InlineData(1, 100, double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity, 100, 100)]
    [InlineData(1, double.NegativeInfinity, 100)]
    [InlineData(1, 100, double.NegativeInfinity)]
    public void AreValid_RejectsInvalidItems(double quantity, double price, double total)
    {
        Assert.False(FinancialItemValidator.AreValid(new[] { CreateItem(quantity, price, total) }));
    }

    [Fact]
    public void AreValid_AcceptsEmptyCollection()
    {
        Assert.True(FinancialItemValidator.AreValid(Array.Empty<ReceiptItem>()));
    }

    [Fact]
    public void AreValid_AcceptsMultipleValidItems()
    {
        Assert.True(FinancialItemValidator.AreValid(new[]
        {
            CreateItem(1, 100, 100),
            CreateItem(2, 50, 100),
            CreateItem(1, 0, 0)
        }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AreValid_RejectsCollectionWithInvalidItem(int invalidIndex)
    {
        var items = new[] { CreateItem(1, 100, 100), CreateItem(1, 100, 100), CreateItem(1, 100, 100) };
        items[invalidIndex] = CreateItem(0, 100, 0);
        Assert.False(FinancialItemValidator.AreValid(items));
    }
}
