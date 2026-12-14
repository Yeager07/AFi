using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptDateParityTests
{
    [Fact]
    public void AllFrozenDocumentsMatchPythonReceiptDates()
    {
        var root = FindFixtureRoot();
        var bytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Hex(bytes));
        using var manifest = JsonDocument.Parse(bytes);
        Assert.Equal(2, manifest.RootElement.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", manifest.RootElement.GetProperty("as_of").GetString());
        var today = new DateOnly(2026, 12, 13);
        var entries = manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73, entries.GetArrayLength());
        var failures = new List<string>();
        int index = 0, matched = 0, blocksCount = 0, withTime = 0, dateOnly = 0, missing = 0;
        foreach (var entry in entries.EnumerateArray())
        {
            index++;
            var relative = entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.True(entry.GetProperty("sha256").GetString() == Hex(bytes), $"Fixture hash mismatch #{index}");
            using var doc = JsonDocument.Parse(bytes);
            var raw = doc.RootElement.GetProperty("input").GetProperty("blocks");
            var expected = doc.RootElement.GetProperty("expected").GetProperty("receipt_datetime").GetString();
            blocksCount += raw.GetArrayLength();
            try
            {
                var blocks = new List<OcrBlock>();
                foreach (var block in raw.EnumerateArray())
                    if (OcrBlockDecoder.TryDecode(block, out var decoded)) blocks.Add(decoded!);
                var rows = ReceiptParsingPipeline.Prepare(blocks);
                var actual = ReceiptDateExtractor.Extract(rows, today);
                if (actual is null) missing++;
                else if (actual.Contains('T')) withTime++;
                else dateOnly++;
                if (string.Equals(expected, actual, StringComparison.Ordinal)) matched++;
                else failures.Add($"#{index}: receipt_datetime mismatch (expected={Kind(expected)}, actual={Kind(actual)})");
            }
            catch (Exception ex)
            {
                // Не выводим содержимое реального чека или текст исключения.
                failures.Add($"#{index}: exception {ex.GetType().Name}");
            }
        }
        Assert.True(matched == 73 && blocksCount == 5620 && withTime == 54 && dateOnly == 10 && missing == 9 && failures.Count == 0,
            $"PASS {matched}/73; blocks={blocksCount}; Dates={withTime + dateOnly}; with_time={withTime}; date_only={dateOnly}; missing={missing}; differences={failures.Count}"
            + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    private static string Kind(string? value) => value is null ? "null" : value.Contains('T') ? "datetime" : "date";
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
