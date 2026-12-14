using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class DateRetryPolicyTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private static OcrRow Row(string text, int i) => new()
    {
        Blocks = [new OcrBlock { Text = text, Confidence = .95,
            BoundingBox = [new(20, 20+i*30), new(220, 20+i*30),
                new(220, 40+i*30), new(20, 40+i*30)] }]
    };
    private static OcrRow[] Rows(string date = "08.13.26 23:14", string register = "РН ККТ 0000000000000001") =>
        new[] { "КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 129.99", register, date }.Select(Row).ToArray();
    private static IReadOnlyList<(string? Text, double Confidence)> Answer(string text = "08.11.26 23:14", double confidence = .95) => [(text, confidence)];
    private static DateRetryResult Run(OcrRow[] rows,
        Func<DateCropPlan, bool, IReadOnlyList<(string? Text, double Confidence)>?> recognize,
        int ocrWidth = 300) => DateRetryPolicy.Retry(rows, 600, 400, ocrWidth, 200, recognize, Today);

    [Fact]
    public void ConsensusPreservesInputAndPassOrder()
    {
        var rows = Rows(); var original = rows[4].Blocks[0]; var points = original.BoundingBox.ToArray();
        var calls = new List<bool>(); DateCropPlan? first = null;
        var result = Run(rows, (plan, contrast) =>
        {
            if (first is null) first = plan; else Assert.Same(first, plan);
            calls.Add(contrast); Assert.Equal(984, plan.OutputWidth); Assert.Equal(120, plan.OutputHeight);
            return Answer();
        });
        Assert.Equal("accepted", result.Status); Assert.Equal("2026-11-08T23:14", result.DateTime);
        Assert.Equal(new[] { false, true }, calls); Assert.Equal(2, result.Attempts.Count);
        Assert.Equal(4, result.RowIndex); Assert.Equal(original.Text, result.Raw);
        Assert.Equal(points, result.BoundingBox!.ToArray()); Assert.Same(original, rows[4].Blocks[0]);
        Assert.Equal("08.13.26 23:14", original.Text); Assert.Equal(points, original.BoundingBox);
        Assert.Null(result.ErrorType);
    }

    [Theory]
    [InlineData("08.12.26 23:14", .95)]
    [InlineData("08.11.26 23:14", .79)]
    [InlineData("08.13.26 23:14", .95)]
    [InlineData("08.11.26 23:15", .95)]
    [InlineData("09.11.26 23:14", .95)]
    [InlineData("08.11.26 23:14", 1.01)]
    [InlineData("08.11.26 23:14", double.NaN)]
    public void RejectsUnconfirmedSecondPass(string text, double confidence)
    {
        var result = Run(Rows(), (_, contrast) => contrast ? Answer(text, confidence) : Answer());
        Assert.Equal("rejected", result.Status); Assert.Null(result.DateTime); Assert.Equal(2, result.Attempts.Count);
    }

    [Fact]
    public void RunsSecondPassEvenIfFirstEmpty()
    {
        int calls = 0;
        var result = Run(Rows(), (_, contrast) => { calls++; return contrast ? Answer() : []; });
        Assert.Equal(2, calls); Assert.Equal("rejected", result.Status);
        Assert.Equal("low_confidence_or_empty", result.Attempts[0].Status);
    }

    [Fact]
    public void EquivalentYearFormatsAgree()
    {
        var result = Run(Rows(), (_, contrast) => Answer(contrast ? "08.11.2026 23:14" : "08.11.26 23:14"));
        Assert.Equal("accepted", result.Status); Assert.Equal("2026-11-08T23:14", result.DateTime);
    }

    [Theory]
    [InlineData("08.11.26 23:14", "РН ККТ 0000000000000001")]
    [InlineData("08.13.26 23:14", "СРОК ГОДНОСТИ")]
    [InlineData("08.13.26 25:14", "РН ККТ 0000000000000001")]
    public void IneligibleDoesNotCallOcr(string date, string register)
    {
        var result = Run(Rows(date, register), (_, _) => throw new InvalidOperationException());
        Assert.Equal("not_eligible", result.Status); Assert.Empty(result.Attempts);
        Assert.Null(result.Raw); Assert.Null(result.RowIndex); Assert.Null(result.DateTime);
    }

    [Fact]
    public void GeometryFailureIsIsolated()
    {
        var result = Run(Rows(), (_, _) => throw new InvalidOperationException(), 100);
        Assert.Equal("error", result.Status); Assert.Equal("ArgumentException", result.ErrorType);
        Assert.Empty(result.Attempts); Assert.Null(result.DateTime);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void OcrExceptionPreservesCompletedAttempts(bool failingPass, int completed)
    {
        var result = Run(Rows(), (_, contrast) => contrast == failingPass ? throw new InvalidOperationException() : Answer());
        Assert.Equal("error", result.Status); Assert.Equal("InvalidOperationException", result.ErrorType);
        Assert.Equal(completed, result.Attempts.Count); Assert.Null(result.DateTime);
    }

    [Fact]
    public void OtherDatePreventsRetry()
    {
        var rows = Rows().Append(Row("Дата изготовления 01.11.26", 5)).ToArray();
        Assert.Equal("not_eligible", Run(rows, (_, _) => throw new InvalidOperationException()).Status);
    }
}
