using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class DamagedReceiptDateDetectorTests
{
    private const string Register = "РН ККТ 0000000000000001";
    private const string Damaged = "08.13.26 23:14";
    private static OcrRow Row(params string[] texts) => new()
    {
        Blocks = texts.Select(text => new OcrBlock
        {
            Text = text, Confidence = .95, BoundingBox = []
        }).ToArray()
    };
    private static OcrRow[] Retail(params OcrRow[] tail) =>
        new[] { Row("КАССОВЫЙ ЧЕК"), Row("ПРИХОД"), Row("ИТОГ 129.99") }.Concat(tail).ToArray();

    [Theory]
    [InlineData("08.11.26 23:14", "08112026", "23:14")]
    [InlineData("08.11.2026 23:14:32", "08112026", "23:14:32")]
    [InlineData(" 08.11.26\t23:14 ", "08112026", "23:14")]
    [InlineData("29.02.24 00:00", "29022024", "00:00")]
    public void ParseValid(string text, string digits, string clock)
    {
        var parsed = DamagedReceiptDateDetector.Parse(text);
        Assert.Equal(digits, parsed.Digits);
        Assert.Equal(clock, parsed.Clock);
        Assert.NotNull(parsed.Value);
        Assert.Equal(DateTimeKind.Unspecified, parsed.Value!.Value.Kind);
    }

    [Theory]
    [InlineData("08.13.26 23:14", "08132026", "23:14")]
    [InlineData("31.02.2026 23:14", "31022026", "23:14")]
    [InlineData("08.11.26 24:00", "08112026", "24:00")]
    [InlineData("08.11.26 23:60", "08112026", "23:60")]
    [InlineData("08.11.26 23:14:60", "08112026", "23:14:60")]
    [InlineData("٠٨.١١.٢٦ 23:14", "٠٨١١20٢٦", "23:14")]
    [InlineData("08.11.26 ٢٣:١٤", "08112026", "٢٣:١٤")]
    public void ParseRetainsPartsWhenInvalid(string text, string digits, string clock)
    {
        var parsed = DamagedReceiptDateDetector.Parse(text);
        Assert.Equal(digits, parsed.Digits);
        Assert.Equal(clock, parsed.Clock);
        Assert.Null(parsed.Value);
    }

    [Theory]
    [InlineData("8.13.26 23:14")]
    [InlineData("08.13.26 3:14")]
    [InlineData("08/13/26 23:14")]
    [InlineData("2026-13-08 23:14")]
    [InlineData("08.13.26")]
    [InlineData("Дата: 08.13.26 23:14")]
    [InlineData("08.13.26 23:14 (МСК)")]
    [InlineData("08.13.1999 23:14")]
    [InlineData("08.13.26 23 14")]
    public void ParseRejectsOtherFormats(string text)
    {
        var parsed = DamagedReceiptDateDetector.Parse(text);
        Assert.Null(parsed.Digits);
        Assert.Null(parsed.Clock);
        Assert.Null(parsed.Value);
    }

    [Theory]
    [InlineData("08.13.26 23:14")]
    [InlineData("31.02.2026 23:14:32")]
    [InlineData("00.11.26 00:00")]
    [InlineData("29.02.26 12:00")]
    [InlineData("٠٨.١١.٢٦ 23:14")]
    public void DetectsImpossibleDate(string text) => Assert.Equal(4, DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(Register), Row(text))));

    [Theory]
    [InlineData("08.11.26 23:14")]
    [InlineData("31.12.2099 23:14")]
    [InlineData("08.13.26 24:00")]
    [InlineData("08.13.26 23:60")]
    [InlineData("08.13.26 23:14:60")]
    [InlineData("08.13.26 ٢٣:١٤")]
    [InlineData("08.13.26 23 14")]
    public void RejectsValidCalendarOrInvalidClock(string text) => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(Register), Row(text))));

    [Theory]
    [InlineData("РН ККТ 12345678", true)]
    [InlineData("PH KKT 12345678", true)]
    [InlineData("рн ккт 12345678", true)]
    [InlineData("РНККТ12345678", true)]
    [InlineData("РН ККТ 1234567", false)]
    [InlineData("РН ККТ: 12345678", false)]
    [InlineData("СРОК ГОДНОСТИ", false)]
    [InlineData("РН ККТ 12345678 текст", false)]
    public void RequiresRegistration(string register, bool expected) => Assert.Equal(expected ? (int?)4 : null, DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(register), Row(Damaged))));

    [Fact]
    public void RequiresSingleBlock() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(Register), Row("08.13.26", "23:14"))));

    [Fact]
    public void RequiresAdjacentRegistration() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(Register), Row("КАССИР"), Row(Damaged))));

    [Fact]
    public void RejectsMultipleDamagedDates() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(Register), Row(Damaged), Row(Register), Row("09.13.26 23:14"))));

    [Theory]
    [InlineData("Дата изготовления 01.11.26")]
    [InlineData("31.02.2026")]
    [InlineData("2026-11-08")]
    public void RejectsOtherDate(string text) => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(Retail(Row(text), Row(Register), Row(Damaged))));

    [Fact]
    public void RejectsUnknownDocument() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(new[] { Row(Register), Row(Damaged) }));

    [Fact]
    public void RejectsPharmacy() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate(new[] { Row("АПТЕКА"), Row("КАССОВЫЙ ЧЕК"), Row("ИТОГ 129.99"), Row(Register), Row(Damaged) }));

    [Fact]
    public void RejectsEmptyRows() => Assert.Null(DamagedReceiptDateDetector.FindDamagedDate([]));

    [Fact]
    public void DoesNotMutateRows()
    {
        var rows = Retail(Row(Register), Row(Damaged));
        var block = rows[4].Blocks[0];
        Assert.Equal(4, DamagedReceiptDateDetector.FindDamagedDate(rows));
        Assert.Same(block, rows[4].Blocks[0]);
        Assert.Equal(Damaged, block.Text);
    }
}
