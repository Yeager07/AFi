using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class InputValidationContractTests
{
    private static readonly DateOnly Today = new(2026, 12, 13);
    private const string Box = "[[10,10],[200,10],[200,30],[10,30]]";
    private static string JsonBlock(string text = "\"ИТОГ 100.00\"", string confidence = "0.99", string bbox = Box) =>
        "{\"text\":" + text + ",\"confidence\":" + confidence + ",\"bbox\":" + bbox + "}";
    private static IReadOnlyList<OcrBlock> Decode(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return OcrBlockDecoder.Decode(doc.RootElement);
    }
    private static OcrBlock Block(double confidence = .99, OcrPoint[]? bbox = null) => new()
    {
        Text = "ИТОГ 100.00", Confidence = confidence,
        BoundingBox = bbox ?? [new(10,10), new(200,10), new(200,30), new(10,30)]
    };
    private static void AssertNoRows(string json) => Assert.Empty(ReceiptParsingPipeline.Prepare(Decode(json)));

    [Fact]
    public void EmptyAndNonArrayJsonProducesEmptyResult()
    {
        foreach (var json in new[] { "null", "[]", "{}", "42", "\"text\"", "true" })
        {
            var blocks = Decode(json);
            Assert.Empty(ReceiptParsingPipeline.Prepare(blocks));
            var result = new ReceiptParser().Parse(blocks, Today);
            Assert.Equal(ReceiptType.Unknown, result.ReceiptType);
            Assert.Empty(result.Items);
            Assert.Null(result.ReceiptTotal);
            Assert.Equal(0d, result.Total);
        }
    }

    [Fact]
    public void MissingFieldsAndNonObjectsAreDiscarded()
    {
        AssertNoRows("[null,42,[],\"text\"]");
        AssertNoRows("[{\"confidence\":1,\"bbox\":" + Box + "},{\"text\":\"ИТОГ\",\"bbox\":" + Box + "},{\"text\":\"ИТОГ\",\"confidence\":1}]");
    }

    [Fact]
    public void InvalidTextNeverReachesRows()
    {
        foreach (var text in new[] { "null", "\"\"", "\" \\n\\t\"", "12", "[\"text\"]", "true" })
            AssertNoRows("[" + JsonBlock(text: text) + "]");
    }

    [Fact]
    public void InvalidConfidenceNeverReachesRows()
    {
        foreach (var score in new[] { "null", "\"0.99\"", "true", "-0.1", "1.01", "1e400" })
            AssertNoRows("[" + JsonBlock(confidence: score) + "]");
        foreach (var score in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.Empty(ReceiptParsingPipeline.Prepare([Block(score)]));
    }

    [Fact]
    public void InvalidBoundingBoxNeverReachesRows()
    {
        foreach (var bbox in new[] { "[]", "{}", "\"bbox\"", "[1,2,3,4]", "[[0,0],[0,0],[0,0]]", "[[0,0,0],[0,0,0],[0,0,0],[0,0,0]]", "[[0,0],[0,0],[0,0],[0,0],[0,0]]" })
            AssertNoRows("[" + JsonBlock(bbox: bbox) + "]");
        foreach (var value in new[] { "null", "\"10\"", "true", "-1", "1e400" })
            AssertNoRows("[" + JsonBlock(bbox: "[[" + value + ",10],[200,10],[200,30],[10,30]]") + "]");
        foreach (var value in new[] { double.NaN, double.PositiveInfinity })
        {
            var block = Block(); block.BoundingBox[0] = new(value, 10);
            Assert.Empty(ReceiptParsingPipeline.Prepare([block]));
        }
    }

    [Fact]
    public void DegenerateGeometryIsDiscardedAndSkewedGeometrySurvives()
    {
        foreach (var bbox in new[] { "[[0,0],[1,0],[1,0],[0,1]]", "[[0,0],[1,1],[2,2],[3,3]]", "[[0,0],[2,2],[0,2],[2,0]]", "[[0,0],[4,0],[1,1],[0,4]]" })
            AssertNoRows("[" + JsonBlock(bbox: bbox) + "]");
        OcrPoint[] points = [new(10,10),new(200,13),new(198,34),new(8,30)];
        foreach (var bbox in new[] { points, points.Reverse().ToArray() })
            Assert.Equal("ИТОГ 100.00", Assert.Single(Assert.Single(ReceiptParsingPipeline.Prepare([Block(bbox: bbox)])).Blocks).Text);
    }

    [Fact]
    public void MixedInputPreservesRowsAndFinancialResult()
    {
        var valid = JsonBlock();
        var expected = Decode("[" + valid + "]");
        var mixed = Decode("[null," + JsonBlock(confidence: "\"0.9\"") + "," + valid + ",{\"text\":\"ИТОГ 999.00\"}]");
        var options = ReceiptJson.CreateOptions();
        var a = ReceiptParsingPipeline.Prepare(expected);
        var b = ReceiptParsingPipeline.Prepare(mixed);
        Assert.Equal(JsonSerializer.Serialize(a.Select(r => r.Blocks), options), JsonSerializer.Serialize(b.Select(r => r.Blocks), options));
        var parser = new ReceiptParser();
        Assert.True(JsonParity.EqualsJson(JsonSerializer.Serialize(parser.Parse(expected, Today), options), JsonSerializer.Serialize(parser.Parse(mixed, Today), options)));
    }

    [Fact]
    public void PreparedCoordinatesDoNotAliasSource()
    {
        var source = Block(); var original = source.BoundingBox.ToArray();
        var rows = ReceiptParsingPipeline.Prepare([source]);
        var prepared = Assert.Single(Assert.Single(rows).Blocks);
        Assert.Equal(original, source.BoundingBox);
        prepared.BoundingBox[0] = new(999, 10);
        Assert.Equal(original, source.BoundingBox);
    }

    [Fact]
    public void ThresholdAndConfidenceBoundariesArePreserved()
    {
        foreach (var threshold in new[] { -1d, double.NaN, double.PositiveInfinity })
            Assert.Empty(ReceiptParsingPipeline.Prepare([Block()], threshold));
        var high = Assert.Single(Assert.Single(ReceiptParsingPipeline.Prepare([Block(1)])).Blocks);
        Assert.Equal(1d, high.Confidence);
        Assert.Empty(ReceiptParsingPipeline.Prepare([Block(0)]));
    }
}
