using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class DateRetryValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private const string Raw = "08.13.26 23:14";
    private static OcrRow Row(string text) => new()
    {
        Blocks = [new OcrBlock { Text = text, Confidence = .95, BoundingBox = [] }]
    };
    private static OcrRow[] Rows(string raw = Raw) =>
        [Row("КАССОВЫЙ ЧЕК"), Row("ПРИХОД"), Row("ИТОГ 129.99"),
         Row("РН ККТ 0000000000000001"), Row(raw)];

    [Theory]
    [InlineData("08.11.26 23:14", .8, "2026-11-08T23:14")]
    [InlineData("08.11.26 23:14", 1, "2026-11-08T23:14")]
    [InlineData("08.11.2026 23:14", .95, "2026-11-08T23:14")]
    [InlineData(" 08.12.26 23:14 ", .95, "2026-12-08T23:14")]
    [InlineData("08.10.26 23:14", .95, "2026-10-08T23:14")]
    public void AcceptsCandidate(string text, double confidence, string expected)
    {
        var attempt = DateRetryValidator.Validate(Rows(), 4, [(text, confidence)], Today);
        Assert.Null(attempt.Status);
        Assert.Equal(text.Trim(), attempt.Text);
        Assert.Equal((double?)confidence, attempt.Confidence);
        Assert.Equal(expected, attempt.Candidate);
    }

    [Theory]
    [InlineData("08.13.26 23:14")]
    [InlineData("09.11.26 23:14")]
    [InlineData("08.11.26 23:15")]
    [InlineData("08.11.26 23:14:00")]
    [InlineData("08.11.26 24:14")]
    [InlineData("08/11/26 23:14")]
    [InlineData("08.11.26")]
    [InlineData("Дата: 08.11.26 23:14")]
    [InlineData("08.11.26 23:14 МСК")]
    [InlineData("")]
    [InlineData("08.11.27 23:14")]
    public void RejectsInvalidCandidate(string text)
    {
        var attempt = DateRetryValidator.Validate(Rows(), 4, [(text, .95)], Today);
        Assert.Null(attempt.Status);
        Assert.Equal(text, attempt.Text);
        Assert.Equal((double?).95, attempt.Confidence);
        Assert.Null(attempt.Candidate);
    }

    [Theory]
    [InlineData(.79)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsConfidence(double confidence)
    {
        var attempt = DateRetryValidator.Validate(Rows(), 4, [("08.11.26 23:14", confidence)], Today);
        Assert.Equal("low_confidence_or_empty", attempt.Status);
        Assert.Null(attempt.Text);
        Assert.Null(attempt.Confidence);
        Assert.Null(attempt.Candidate);
    }

    [Fact]
    public void RejectsNullResponse() => Assert.Equal("low_confidence_or_empty",
        DateRetryValidator.Validate(Rows(), 4, null, Today).Status);

    [Fact]
    public void RejectsEmptyResponse() => Assert.Equal("low_confidence_or_empty",
        DateRetryValidator.Validate(Rows(), 4, [], Today).Status);

    [Fact]
    public void RejectsNullText() => Assert.Equal("low_confidence_or_empty",
        DateRetryValidator.Validate(Rows(), 4, [(null, .95)], Today).Status);

    [Fact]
    public void CombinesBlocksInOrderAndUsesMinimumConfidence()
    {
        var attempt = DateRetryValidator.Validate(Rows(), 4,
            [(" 08.11.26 ", .99), (" 23:14 ", .83)], Today);
        Assert.Equal("08.11.26 23:14", attempt.Text);
        Assert.Equal((double?).83, attempt.Confidence);
        Assert.Equal("2026-11-08T23:14", attempt.Candidate);
    }

    [Fact]
    public void RejectsOneLowConfidenceBlock() => Assert.Equal("low_confidence_or_empty",
        DateRetryValidator.Validate(Rows(), 4, [("08.11.26", .99), ("23:14", .79)], Today).Status);

    [Fact]
    public void RejectsFutureDateWithOneChangedDigit() => Assert.Null(
        DateRetryValidator.Validate(Rows("18.13.26 23:14"), 4, [("18.12.26 23:14", .95)], Today).Candidate);

    [Fact]
    public void AcceptsToday() => Assert.Equal("2026-12-13T23:14",
        DateRetryValidator.Validate(Rows("13.13.26 23:14"), 4, [("13.12.26 23:14", .95)], Today).Candidate);

    [Fact]
    public void RechecksDocumentContext()
    {
        var rows = Rows();
        rows[3] = Row("ПРОИЗВОДСТВО");
        Assert.Null(DateRetryValidator.Validate(rows, 4, [("08.11.26 23:14", .95)], Today).Candidate);
    }

    [Fact]
    public void DoesNotMutateSource()
    {
        var rows = Rows();
        var row = rows[4];
        var block = row.Blocks[0];
        Assert.Equal("2026-11-08T23:14", DateRetryValidator.Validate(rows, 4,
            [("08.11.26 23:14", .95)], Today).Candidate);
        Assert.Same(row, rows[4]);
        Assert.Same(block, rows[4].Blocks[0]);
        Assert.Equal(Raw, block.Text);
    }
}
