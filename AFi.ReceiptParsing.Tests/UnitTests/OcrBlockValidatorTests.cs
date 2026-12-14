using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrBlockValidatorTests
{
    private static OcrPoint[] Box() => [new(10, 10), new(200, 10), new(200, 30), new(10, 30)];

    private static OcrBlock Block(string text = "Тест", double confidence = 0.99,
        OcrPoint[]? bbox = null) => new()
    {
        Text = text, Confidence = confidence, BoundingBox = bbox ?? Box()
    };

    [Fact]
    public void NullBlockAndNullBoundingBoxAreRejected()
    {
        Assert.False(OcrBlockValidator.IsValid(null));
        Assert.False(OcrBlockValidator.IsValid(new OcrBlock { Text = "Тест", Confidence = 1, BoundingBox = null! }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t")]
    [InlineData("\u001c\u001d\u001e\u001f")]
    [InlineData("\u0085\u00a0\u202f\u3000")]
    public void BlankTextIsRejected(string? text) =>
        Assert.False(OcrBlockValidator.IsValid(Block(text: text!)));

    [Theory]
    [InlineData("Тест")]
    [InlineData("\u200b")]
    [InlineData(" *** ")]
    public void NonBlankTextIsAcceptedAtValidationStage(string text) =>
        Assert.True(OcrBlockValidator.IsValid(Block(text: text)));

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidConfidenceIsRejected(double value) =>
        Assert.False(OcrBlockValidator.IsValid(Block(confidence: value)));

    [Theory]
    [InlineData(0d)]
    [InlineData(0.59)]
    [InlineData(0.6)]
    [InlineData(1d)]
    public void ConfidenceThresholdIsNotAppliedDuringValidation(double value) =>
        Assert.True(OcrBlockValidator.IsValid(Block(confidence: value)));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void BoundingBoxRequiresFourPoints(int count) =>
        Assert.False(OcrBlockValidator.IsValid(Block(bbox: new OcrPoint[count])));

    [Theory]
    [InlineData(-1d)]
    [InlineData(1_000_000_001d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidCoordinateIsRejectedOnEitherAxis(double value)
    {
        var x = Box(); x[0] = new OcrPoint(value, x[0].Y);
        var y = Box(); y[0] = new OcrPoint(y[0].X, value);
        Assert.False(OcrBlockValidator.IsValid(Block(bbox: x)));
        Assert.False(OcrBlockValidator.IsValid(Block(bbox: y)));
    }

    [Fact]
    public void ConvexSkewedAndBoundaryGeometryIsAcceptedInBothDirections()
    {
        OcrPoint[] skewed = [new(10, 10), new(200, 13), new(198, 34), new(8, 30)];
        OcrPoint[] boundary = [new(0, 0), new(1e9, 0), new(1e9, 1e9), new(0, 1e9)];
        foreach (var points in new[] { skewed, boundary })
        {
            Assert.True(OcrBlockValidator.IsValid(Block(bbox: points)));
            Assert.True(OcrBlockValidator.IsValid(Block(bbox: points.Reverse().ToArray())));
        }
    }

    [Fact]
    public void DegenerateAndNonConvexGeometryIsRejected()
    {
        OcrPoint[][] invalid =
        [
            [new(0, 0), new(1, 0), new(1, 0), new(0, 1)],
            [new(0, 0), new(1, 1), new(2, 2), new(3, 3)],
            [new(0, 0), new(2, 2), new(0, 2), new(2, 0)],
            [new(0, 0), new(4, 0), new(1, 1), new(0, 4)],
            [new(0, 0), new(1, 0), new(2, 0), new(0, 2)]
        ];
        foreach (var points in invalid)
            Assert.False(OcrBlockValidator.IsValid(Block(bbox: points)));
    }

    [Fact]
    public void ValidationDoesNotMutateInput()
    {
        var points = Box(); var original = points.ToArray();
        var block = Block(text: "  Тест  ", confidence: 0.59, bbox: points);
        Assert.True(OcrBlockValidator.IsValid(block));
        Assert.Same(points, block.BoundingBox);
        Assert.Equal(original, block.BoundingBox);
        Assert.Equal("  Тест  ", block.Text);
        Assert.Equal(0.59, block.Confidence);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1}")]
    [InlineData("{\"text\":\"Тест\",\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"confidence\":1,\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":12,\"confidence\":1,\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":true,\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":\"0.99\",\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":null,\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1e400,\"bbox\":[[0,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":null}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":[1,2,3,4]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":[[0,0],[1,0],[1,1],[0,1,2]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":[[false,0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":[[\"0\",0],[1,0],[1,1],[0,1]]}")]
    [InlineData("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":[[1e400,0],[1,0],[1,1],[0,1]]}")]
    public void MalformedJsonBlockIsRejectedWithoutCoercion(string json)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.False(OcrBlockDecoder.TryDecode(doc.RootElement, out var block));
        Assert.Null(block);
    }

    [Fact]
    public void TolerantDecoderSkipsBadEntriesAndPreservesOrderAndCopies()
    {
        const string json = """
            [null, {"text":"Первый","confidence":0,"bbox":[[0,0],[2,0],[2,2],[0,2]],"confirmed_total":99},
             {"text":"Ошибка","confidence":true,"bbox":[[0,0],[2,0],[2,2],[0,2]]},
             {"text":"Второй","confidence":1,"bbox":[[1,2],[3,2],[3,4],[1,4]]}]
            """;
        using var doc = JsonDocument.Parse(json);
        var first = OcrBlockDecoder.Decode(doc.RootElement);
        var second = OcrBlockDecoder.Decode(doc.RootElement);
        Assert.Equal(new[] { "Первый", "Второй" }, first.Select(x => x.Text));
        Assert.All(first, x => Assert.True(OcrBlockValidator.IsValid(x)));
        Assert.NotSame(first[0].BoundingBox, second[0].BoundingBox);
        first[0].BoundingBox[0] = new OcrPoint(999, 999);
        Assert.Equal(new OcrPoint(0, 0), second[0].BoundingBox[0]);
        using var serialized = JsonDocument.Parse(JsonSerializer.Serialize(second[0], ReceiptJson.CreateOptions()));
        Assert.Equal(3, serialized.RootElement.EnumerateObject().Count());
        Assert.False(serialized.RootElement.TryGetProperty("confirmed_total", out _));
        Assert.Equal(json, doc.RootElement.GetRawText());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("\"text\"")]
    [InlineData("[]")]
    public void NonArrayOrEmptyInputProducesNoBlocks(string json)
    {
        using var doc = JsonDocument.Parse(json);
        Assert.Empty(OcrBlockDecoder.Decode(doc.RootElement));
    }

    [Theory]
    [InlineData("[[0,0],[499999999,500000000],[999999997,999999999],[499999998,499999999]]", true)]
    [InlineData("[[0.0,0.0],[499999999.0,500000000.0],[999999997.0,999999999.0],[499999998.0,499999999.0]]", false)]
    [InlineData("[[0.0,0],[499999999,500000000],[999999997,999999999],[499999998,499999999]]", false)]
    [InlineData("[[0,0],[499999999,500000000],[999999997,999999999],[499999998,499999999.0]]", false)]
    public void LargeThinGeometryMatchesPythonIntegerAndFloatSemantics(string bbox, bool expected)
    {
        using var doc = JsonDocument.Parse("{\"text\":\"Тест\",\"confidence\":1,\"bbox\":" + bbox + "}");
        Assert.Equal(expected, OcrBlockDecoder.TryDecode(doc.RootElement, out var block));
        Assert.Equal(expected, OcrBlockValidator.IsValid(block));
    }
}
