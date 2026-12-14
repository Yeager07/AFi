using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptDateCandidateCollectorTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);
    private static OcrRow[] Rows(params string[] lines) => lines.Select(line => new OcrRow
    {
        Blocks = [new OcrBlock { Text = line, Confidence = 1, BoundingBox = [] }]
    }).ToArray();

    [Theory]
    [InlineData("Дата: 07.12.26 18:45", "18:45")]
    [InlineData("Дата покупки: 07.12.26", null)]
    [InlineData("Дата и время: 07.12.26T18:45:32", "18:45:32")]
    [InlineData("Дата операции: 07.12.26 8:45", "08:45")]
    [InlineData("Время покупки: 07.12.26 18:45", "18:45")]
    [InlineData("РН ККТ: 12345 07.12.26 18:45", "18:45")]
    [InlineData("Кассир 07.12.26", null)]
    [InlineData("Дата: 07.12.26 25:61", null)]
    public void AcceptsExplicitOrFiscalDate(string line, string? clock)
    {
        var candidate = Assert.Single(ReceiptDateCandidateCollector.Collect(Rows(line), ReceiptType.Products, Today));
        Assert.Equal((new DateOnly(2026, 12, 7), clock), candidate);
    }

    [Theory]
    [InlineData("Годен до 07.12.26 18:45")]
    [InlineData("Срок годности 07.12.26")]
    [InlineData("Дата изготовления: 07.12.26")]
    [InlineData("Дата производства: 07.12.26")]
    [InlineData("Дата рождения: 07.12.26")]
    [InlineData("Отправление 07.12.26 18:45")]
    [InlineData("Прибытие 07.12.26 18:45")]
    [InlineData("Дата концерта: 07.12.26")]
    [InlineData("Дата мероприятия: 07.12.26")]
    [InlineData("Дата поездки: 07.12.26")]
    [InlineData("Дата заказа: 07.12.26")]
    [InlineData("Дата доставки: 07.12.26")]
    [InlineData("Акция 07.12.26")]
    [InlineData("Розыгрыш 07.12.26")]
    [InlineData("07.12.26 18:45")]
    [InlineData("Дата: 31.02.26")]
    [InlineData("Дата: 13.12.26")]
    public void RejectsExcludedOrUnconfirmedDates(string line) =>
        Assert.Empty(ReceiptDateCandidateCollector.Collect(Rows(line), ReceiptType.Products, Today));

    [Theory]
    [InlineData("Дата:", "07.12.26 18:45", "18:45")]
    [InlineData("Дата: 07.12.26", "Время: 18:45", "18:45")]
    [InlineData("Дата: 07.12.26", "18:45:32", "18:45:32")]
    [InlineData("Дата: 07.12.26", "18:45 (МСК)", null)]
    [InlineData("РН ККТ 12345", "07.12.26 18:45", "18:45")]
    [InlineData("РН ККТ 12345", "07.12.26 18 45", null)]
    [InlineData("07.12.26 18:45", "РН ККТ 12345", "18:45")]
    public void HandlesAdjacentRows(string first, string second, string? clock)
    {
        var candidate = Assert.Single(ReceiptDateCandidateCollector.Collect(Rows(first, second), ReceiptType.Products, Today));
        Assert.Equal((new DateOnly(2026, 12, 7), clock), candidate);
    }

    [Fact]
    public void RejectsBareDateNearFiscalMetadata() => Assert.Empty(ReceiptDateCandidateCollector.Collect(Rows("РН ККТ 12345", "07.12.26"), ReceiptType.Products, Today));

    [Fact]
    public void RejectsSplitExpiry() => Assert.Empty(ReceiptDateCandidateCollector.Collect(Rows("РН ККТ 12345", "Годен до", "07.12.26 18:45"), ReceiptType.Products, Today));

    [Fact]
    public void RejectsUnknownType() => Assert.Empty(ReceiptDateCandidateCollector.Collect(Rows("Дата: 07.12.26 18:45"), ReceiptType.Unknown, Today));

    [Fact]
    public void AcceptsTerminalDate() => Assert.Equal((new DateOnly(2026, 12, 7), "18:45"), Assert.Single(ReceiptDateCandidateCollector.Collect(Rows("Дата (местная) 07.12.26 18:45"), ReceiptType.Terminal, Today)));

    [Fact]
    public void AcceptsTransferDate() => Assert.Equal((new DateOnly(2026, 10, 15), "08:20:47"), Assert.Single(ReceiptDateCandidateCollector.Collect(Rows("Чек по операции", "15 октября 2026 08:20:47 (МСК)"), ReceiptType.Transfer, Today)));

    [Fact]
    public void AcceptsPaidFormDateOnly()
    {
        var candidate = Assert.Single(ReceiptDateCandidateCollector.Collect(Rows("БЛАНК-ЗАКАЗ от 06.12.2026", "Состояние Оплачен", "Дата оплаты: 07.12.2026"), ReceiptType.Form, Today));
        Assert.Equal((new DateOnly(2026, 12, 7), (string?)null), candidate);
    }

    [Fact]
    public void RejectsUnpaidForm() => Assert.Empty(ReceiptDateCandidateCollector.Collect(Rows("БЛАНК-ЗАКАЗ", "Не оплачен", "Дата оплаты: 07.12.2026"), ReceiptType.Form, Today));

    [Fact]
    public void AcceptsSplitFormPaymentDate() => Assert.Single(ReceiptDateCandidateCollector.Collect(Rows("Состояние Оплачен", "Дата оплаты:", "07.12.2026"), ReceiptType.Form, Today));

    [Fact]
    public void RetainsConflictingCandidates()
    {
        var candidates = ReceiptDateCandidateCollector.Collect(Rows("Дата: 07.12.26 18:45", "Дата: 08.12.26 18:46"), ReceiptType.Products, Today);
        Assert.Equal(2, candidates.Count);
        Assert.Equal(new DateOnly(2026, 12, 7), candidates[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 8), candidates[1].Date);
    }

    [Fact]
    public void RetainsDuplicateCandidates() => Assert.Equal(2, ReceiptDateCandidateCollector.Collect(Rows("Дата: 07.12.26 18:45", "Дата: 07.12.26 18:45"), ReceiptType.Products, Today).Count);

    [Fact]
    public void EmptyInput() => Assert.Empty(ReceiptDateCandidateCollector.Collect([], ReceiptType.Products, Today));

    [Fact]
    public void NullInput() => Assert.Empty(ReceiptDateCandidateCollector.Collect(null, ReceiptType.Products, Today));
}
