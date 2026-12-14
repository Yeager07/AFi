using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptDatePatternsTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);

    [Theory]
    [InlineData("07.12.2026")]
    [InlineData("07.12.26")]
    [InlineData("07/12/2026")]
    [InlineData("07-12-2026")]
    [InlineData("2026-12-07")]
    [InlineData("07 .12.26")]
    [InlineData("7 декабря 2026")]
    [InlineData("7 ДЕКАБРЯ 2026")]
    [InlineData("٠٧.١٢.20٢٦")]
    public void ReadsDate(string text) => Assert.Equal(new DateOnly(2026, 12, 7), ReceiptDatePatterns.ReadDate(ReceiptDatePatterns.FullDate.Match(text), Today));

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("29.02.2026")]
    [InlineData("00.12.26")]
    [InlineData("08.13.26")]
    [InlineData("21.081.2025")]
    [InlineData("15.11.261")]
    [InlineData("13.12.2026")]
    [InlineData("07/12-2026")]
    [InlineData("101.98.133")]
    [InlineData("07.12.1999")]
    [InlineData("٠٧.١٢.٢٠٢٦")]
    public void RejectsDate(string text) => Assert.Null(ReceiptDatePatterns.ReadDate(ReceiptDatePatterns.FullDate.Match(text), Today));

    [Fact]
    public void LeapYear() => Assert.Equal(new DateOnly(2024, 2, 29), ReceiptDatePatterns.ReadDate(ReceiptDatePatterns.FullDate.Match("29.02.2024"), Today));

    [Fact]
    public void FindsDateInsideFiscalLine() => Assert.Equal(new DateOnly(2026, 12, 7), ReceiptDatePatterns.ReadDate(ReceiptDatePatterns.Date.Match("РН ККТ: 12345 07.12.26 18:45"), Today));

    [Theory]
    [InlineData("18:45", "18:45")]
    [InlineData("8:45", "08:45")]
    [InlineData(" 18:45:32", "18:45:32")]
    [InlineData("T18:45:32", "18:45:32")]
    [InlineData("Время: 18:45", "18:45")]
    [InlineData("08:20:47 (МСК)", "08:20:47")]
    [InlineData("00:00", "00:00")]
    [InlineData("23:59:59", "23:59:59")]
    [InlineData("٨:٤٥", "08:٤٥")]
    public void ReadsClock(string text, string expected) => Assert.Equal(expected, ReceiptDatePatterns.ReadClock(ReceiptDatePatterns.Time.Match(text)));

    [Theory]
    [InlineData("25:61")]
    [InlineData("24:00")]
    [InlineData("18:60")]
    [InlineData("18:45:60")]
    [InlineData("18 45")]
    [InlineData("18:45:3")]
    [InlineData("18:451")]
    [InlineData("abc 18:45")]
    public void RejectsClock(string text) => Assert.Null(ReceiptDatePatterns.ReadClock(ReceiptDatePatterns.Time.Match(text)));

    [Theory]
    [InlineData("Время: 18:45", true)]
    [InlineData("18:45:32", true)]
    [InlineData("T18:45", false)]
    [InlineData("18:45 (МСК)", false)]
    public void SplitTimeRequiresWholeLine(string text, bool expected) => Assert.Equal(expected, ReceiptDatePatterns.SplitTime.IsMatch(text));
}
