using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptDateExtractorTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);
    private const string Header = "БЛАНК-ЗАКАЗ 1234-123456789-1 от 01.01.2026";

    private static IReadOnlyList<OcrRow> Rows(string[] lines, bool confirmed = false) =>
        lines.Select((text, index) => new OcrRow
        {
            Blocks = [new OcrBlock
            {
                Text = text, Confidence = 1, BoundingBox = [],
                OrderFormItems = index == 0 && confirmed ? new ReceiptItem[]
                {
                    new() { Name = "Товар", NameRaw = "Товар", Quantity = 1, Price = 100, Total = 100 }
                } : null
            }]
        }).ToArray();

    private static string? Retail(params string[] lines) => ReceiptDateExtractor.Extract(
        Rows(["КАССОВЫЙ ЧЕК", "ПРИХОД", "МОЛОКО 100.00", "ИТОГ 100.00", .. lines]), Today);

    [Theory]
    [InlineData("Дата: 07.12.26 18:45", "2026-12-07T18:45")]
    [InlineData("Дата: 07.12.26 8:45:32", "2026-12-07T08:45:32")]
    [InlineData("Дата: 07.12.26", "2026-12-07")]
    [InlineData("Дата: 07.12.26 25:61", "2026-12-07")]
    [InlineData("Дата: 2026-12-07T18:45:32", "2026-12-07T18:45:32")]
    [InlineData("Дата: 31.02.2026", null)]
    [InlineData("Дата: 13.12.2026", null)]
    [InlineData("Годен до 07.12.26 18:45", null)]
    [InlineData("ЧЕК: 101.98.133", null)]
    [InlineData("18:45", null)]
    public void SingleCandidate(string line, string? expected) => Assert.Equal(expected, Retail(line));

    [Theory]
    [InlineData("Дата: 07.12.26 18:45", "Дата: 07.12.26 18:45", "2026-12-07T18:45")]
    [InlineData("Дата: 07.12.26 18:45", "Дата: 07.12.26 18:46", "2026-12-07")]
    [InlineData("Дата: 07.12.26", "Дата: 07.12.26 18:45", "2026-12-07T18:45")]
    [InlineData("Дата: 07.12.26 18:45", "Дата: 07.12.26", "2026-12-07T18:45")]
    [InlineData("Дата: 07.12.26", "Дата: 07.12.26", "2026-12-07")]
    [InlineData("Дата: 07.12.26 18:45", "Дата: 08.12.26 18:45", null)]
    [InlineData("Дата: 07.12.26 18:45", "Дата: 07.12.26 18:45:00", "2026-12-07")]
    [InlineData("Дата: 07.12.26", "Время: 18:45", "2026-12-07T18:45")]
    [InlineData("Дата:", "07.12.26 18:45", "2026-12-07T18:45")]
    [InlineData("РН ККТ 12345", "07.12.26 18 45", "2026-12-07")]
    public void MultipleLines(string first, string second, string? expected) => Assert.Equal(expected, Retail(first, second));

    [Fact]
    public void NullRows() => Assert.Null(ReceiptDateExtractor.Extract(null, Today));

    [Fact]
    public void EmptyRows() => Assert.Null(ReceiptDateExtractor.Extract([], Today));

    [Fact]
    public void UnknownDocument() => Assert.Null(ReceiptDateExtractor.Extract(Rows(["Дата: 07.12.26 18:45"]), Today));

    [Fact]
    public void PaidFormFallback() => Assert.Equal("2026-01-01", ReceiptDateExtractor.Extract(Rows([Header, "Оплачен"], true), Today));

    [Fact]
    public void ExplicitPaymentPriority() => Assert.Equal("2026-01-02T12:30", ReceiptDateExtractor.Extract(Rows([Header, "Оплачен", "Дата оплаты: 02.01.2026 12:30"], true), Today));

    [Fact]
    public void InvalidPaymentBlocksFallback() => Assert.Null(ReceiptDateExtractor.Extract(Rows([Header, "Оплачен", "Дата оплаты: 31.02.2026"], true), Today));

    [Fact]
    public void ConflictingPaymentDatesBlockFallback() => Assert.Null(ReceiptDateExtractor.Extract(Rows([Header, "Оплачен", "Дата оплаты: 02.01.2026", "Дата оплаты: 03.01.2026"], true), Today));

    [Fact]
    public void UnpaidFormWithExplicitDate() => Assert.Null(ReceiptDateExtractor.Extract(Rows([Header, "Не оплачен", "Дата оплаты: 02.01.2026"], true), Today));

    [Fact]
    public void UnconfirmedForm() => Assert.Null(ReceiptDateExtractor.Extract(Rows([Header, "Оплачен"]), Today));

    [Fact]
    public void TransferDate() => Assert.Equal("2026-10-15T08:20:47", ReceiptDateExtractor.Extract(Rows(["СБЕР БАНК", "Чек по операции", "15 октября 2026 08:20:47 (МСК)", "Перевод по СБП", "Сумма перевода", "500.00"]), Today));

    [Fact]
    public void DoesNotMutateRows()
    {
        var rows = Rows(["КАССОВЫЙ ЧЕК", "ИТОГ 100.00", "Дата: 07.12.26 18:45"]);
        var block = rows[2].Blocks[0];
        Assert.Equal("2026-12-07T18:45", ReceiptDateExtractor.Extract(rows, Today));
        Assert.Same(block, rows[2].Blocks[0]);
        Assert.Equal("Дата: 07.12.26 18:45", block.Text);
    }
}
