using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OrderFormDateResolverTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);
    private const string Header = "БЛАНК-ЗАКАЗ 1234-123456789-1 от ";

    // Синтетические подготовленные строки с результатом восстановления бланка.
    private static IReadOnlyList<OcrRow> Rows(string[] lines, bool confirmed = true, double quantity = 1)
    {
        return lines.Select((text, index) => new OcrRow
        {
            Blocks = [new OcrBlock
            {
                Text = text, Confidence = 1, BoundingBox = [],
                OrderFormItems = index == 0 && confirmed ? new ReceiptItem[]
                {
                    new() { Name = "Товар", NameRaw = "Товар", Quantity = quantity, Price = 100, Total = 100 }
                } : null
            }]
        }).ToArray();
    }

    [Theory]
    [InlineData("01.01.2026")]
    [InlineData("01.01.26")]
    [InlineData("01/01/2026")]
    [InlineData("01-01-2026")]
    [InlineData("2026-01-01")]
    [InlineData("1 января 2026")]
    public void ReadsConfirmedOrderDate(string date)
    {
        Assert.Equal(new DateOnly(2026, 1, 1), OrderFormDateResolver.Resolve(
            Rows([Header + date, "Оплачен"]), Today));
    }

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("13.12.2026")]
    [InlineData("21.081.2025")]
    [InlineData("01.01.2026 12:30")]
    [InlineData("01.01.2026 текст")]
    [InlineData("01/01-2026")]
    public void RejectsInvalidOrderDate(string date)
    {
        Assert.Null(OrderFormDateResolver.Resolve(Rows([Header + date, "Оплачен"]), Today));
    }

    [Theory]
    [InlineData("Дата оплаты: 02.01.2026 12:30")]
    [InlineData("Дата оплаты: 31.02.2026")]
    [InlineData("Дата оплаты:")]
    [InlineData("ДАТА ОПЛАТЫ")]
    public void DoesNotReplaceExplicitPaymentDate(string label)
    {
        Assert.Null(OrderFormDateResolver.Resolve(Rows([Header + "01.01.2026", "Оплачен", label]), Today));
    }

    [Theory]
    [InlineData("Не оплачен")]
    [InlineData("Отклонено")]
    [InlineData("Состояние неизвестно")]
    public void RejectsUnconfirmedPayment(string status)
    {
        Assert.Null(OrderFormDateResolver.Resolve(Rows([Header + "01.01.2026", status]), Today));
    }

    [Fact]
    public void RequiresRecoveredItems() => Assert.Null(OrderFormDateResolver.Resolve(
        Rows([Header + "01.01.2026", "Оплачен"], confirmed: false), Today));

    [Fact]
    public void RequiresFinanciallyValidItems() => Assert.Null(OrderFormDateResolver.Resolve(
        Rows([Header + "01.01.2026", "Оплачен"], quantity: 0), Today));

    [Fact]
    public void RejectsDuplicateHeaders() => Assert.Null(OrderFormDateResolver.Resolve(
        Rows([Header + "01.01.2026", Header + "01.01.2026", "Оплачен"]), Today));

    [Fact]
    public void RequiresOrderNumber() => Assert.Null(OrderFormDateResolver.Resolve(
        Rows(["БЛАНК-ЗАКАЗ от 01.01.2026", "Оплачен"]), Today));

    [Fact]
    public void RejectsOtherDocumentTypes() => Assert.Null(OrderFormDateResolver.Resolve(
        Rows(["КАССОВЫЙ ЧЕК", "ИТОГ 100.00"]), Today));

    [Fact]
    public void EmptyRows() => Assert.Null(OrderFormDateResolver.Resolve([], Today));

    [Fact]
    public void AcceptsToday() => Assert.Equal(Today, OrderFormDateResolver.Resolve(
        Rows([Header + "12.12.2026", "Оплачен"]), Today));

    [Fact]
    public void DoesNotMutateRows()
    {
        var rows = Rows([Header + "01.01.2026", "Оплачен"]);
        var block = rows[0].Blocks[0];
        var items = block.OrderFormItems;
        Assert.Equal(new DateOnly(2026, 1, 1), OrderFormDateResolver.Resolve(rows, Today));
        Assert.Same(block, rows[0].Blocks[0]);
        Assert.Same(items, block.OrderFormItems);
        Assert.Equal(Header + "01.01.2026", block.Text);
        Assert.Equal(1d, items![0].Quantity);
    }
}
