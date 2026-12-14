using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

/// <summary>Финансовые эталоны, ранее подтверждённые по оригиналам фотографий.</summary>
public sealed class IndependentFinancialReferenceTests
{
    // Значения перенесены из AFi/ocr/test_parser.py (VERIFIED_RECEIPT_TOTALS и VERIFIED_FORM_ITEMS).
    [Theory]
    [InlineData("025_Magnit_2", "129.99")]
    [InlineData("015_Faberlik_1", "2072")]
    [InlineData("016_Faberlik_2", "989")]
    public void MatchesOriginalReference(string id, string totalText)
    {
        var root = FindFixtureRoot();
        var bytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Hex(bytes));
        using var manifest = JsonDocument.Parse(bytes);
        var m = manifest.RootElement;
        Assert.Equal(2, m.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", m.GetProperty("as_of").GetString());
        var entry = Assert.Single(m.GetProperty("fixtures").EnumerateArray(), e =>
            e.GetProperty("id").GetString() == id && e.GetProperty("source").GetString() == "archive");
        var relative = $"archive/{id}.json";
        Assert.Equal(relative, entry.GetProperty("path").GetString());
        bytes = File.ReadAllBytes(Path.Combine(root, relative));
        Assert.Equal(entry.GetProperty("sha256").GetString(), Hex(bytes));
        using var fixture = JsonDocument.Parse(bytes);
        var f = fixture.RootElement;
        Assert.Equal(id, f.GetProperty("id").GetString());
        Assert.Equal("archive", f.GetProperty("source").GetString());
        var blocks = new List<OcrBlock>();
        foreach (var raw in f.GetProperty("input").GetProperty("blocks").EnumerateArray())
            if (OcrBlockDecoder.TryDecode(raw, out var decoded)) blocks.Add(decoded!);
        IReceiptParser parser = new ReceiptParser();
        var result = parser.Parse(blocks, new DateOnly(2026, 12, 13));
        decimal expectedTotal = decimal.Parse(totalText, CultureInfo.InvariantCulture);
        Assert.True(result.ReceiptTotal is double, "Recognized total missing.");
        Assert.True(ExactDecimal(result.ReceiptTotal.GetValueOrDefault()) == expectedTotal, "Recognized total differs from original reference.");
        Assert.True(ExactDecimal(result.Total) == expectedTotal, "Item sum differs from original reference.");
        Assert.NotEmpty(result.Items);

        // Как в Python: сравниваем мультимножество троек без учёта названий и порядка.
        (decimal Quantity, decimal Price, decimal Total)[] expected = id switch
        {
            "015_Faberlik_1" => [(1,559,559),(1,444,444),(1,599,599),(1,2,2),(1,319,319),(1,149,149)],
            "016_Faberlik_2" => [(1,180,180),(1,87,87),(2,311,622),(1,.25m,.25m),(1,.25m,.25m),(1,.5m,.5m),(1,99,99)],
            _ => []
        };
        if (expected.Length > 0)
        {
            var actual = result.Items.Select(i => (ExactDecimal(i.Quantity), ExactDecimal(i.Price), ExactDecimal(i.Total)));
            Assert.True(expected.Order().SequenceEqual(actual.Order()), "Item triples differ from original reference.");
        }
    }

    // Эквивалент Decimal(str(float)) для денежных значений этих эталонов.
    private static decimal ExactDecimal(double value) => decimal.Parse(
        value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
    private static string Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string FindFixtureRoot()
    {
        var explicitPath = Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");
        if (!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "ocr", "fixtures_private");
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        }
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found.");
    }
}
