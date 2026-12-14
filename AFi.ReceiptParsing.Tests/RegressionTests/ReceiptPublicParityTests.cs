using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptPublicParityTests
{
    [Fact]
    public void AllFrozenDocumentsMatchPublicParserJson()
    {
        var root = FindFixtureRoot();
        var bytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Hex(bytes));
        using var manifest = JsonDocument.Parse(bytes);
        Assert.Equal(2, manifest.RootElement.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", manifest.RootElement.GetProperty("as_of").GetString());
        var entries = manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73, entries.GetArrayLength());
        var today = new DateOnly(2026, 12, 13);
        IReceiptParser parser = new ReceiptParser();
        var options = ReceiptJson.CreateOptions();
        var failures = new List<string>();
        int index = 0, matched = 0, blocksCount = 0, itemCount = 0;
        int withTime = 0, dateOnly = 0, missing = 0;
        foreach (var entry in entries.EnumerateArray())
        {
            index++;
            var relative = entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.True(entry.GetProperty("sha256").GetString() == Hex(bytes), $"Fixture hash mismatch #{index}");
            using var doc = JsonDocument.Parse(bytes);
            var raw = doc.RootElement.GetProperty("input").GetProperty("blocks");
            var expected = doc.RootElement.GetProperty("expected");
            blocksCount += raw.GetArrayLength();
            try
            {
                var blocks = new List<OcrBlock>();
                foreach (var block in raw.EnumerateArray())
                    if (OcrBlockDecoder.TryDecode(block, out var decoded)) blocks.Add(decoded!);
                var before = JsonSerializer.SerializeToElement(blocks, options);
                var result = parser.Parse(blocks, today);
                var actual = JsonSerializer.SerializeToElement(result, options);
                itemCount += result.Items.Count;
                if (result.ReceiptDateTime is null) missing++;
                else if (result.ReceiptDateTime.Contains('T')) withTime++;
                else dateOnly++;
                int previous = failures.Count;
                Compare(expected, actual, "result", index, failures);
                if (!JsonElement.DeepEquals(before, JsonSerializer.SerializeToElement(blocks, options)))
                    failures.Add($"#{index}: input mutated");
                if (previous == failures.Count) matched++;
            }
            catch (Exception ex)
            {
                // Исключения могут содержать приватные данные; выводим только тип.
                failures.Add($"#{index}: exception {ex.GetType().Name}");
            }
        }
        Assert.True(matched == 73 && blocksCount == 5620 && itemCount == 392 &&
            withTime == 54 && dateOnly == 10 && missing == 9 && failures.Count == 0,
            $"PASS {matched}/73; blocks={blocksCount}; items={itemCount}; with_time={withTime}; date_only={dateOnly}; missing={missing}; differences={failures.Count}"
            + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    private static readonly HashSet<string> KnownFields = new(StringComparer.Ordinal)
    {
        "receipt_type", "receipt_total", "total", "items", "receipt_datetime",
        "name", "name_raw", "quantity", "price", "total_raw", "price_raw", "payment_raw",
        "price_before_discount", "discount", "receipt_total_raw", "total_raw_text",
        "price_inferred", "ocr_price_tokens"
    };

    private static string SafeField(string name) => KnownFields.Contains(name) ? name : "[extra]";

    private static void Compare(JsonElement expected, JsonElement actual, string path,
        int index, List<string> failures)
    {
        if (JsonElement.DeepEquals(expected, actual)) return;
        if (expected.ValueKind == JsonValueKind.Array && actual.ValueKind == JsonValueKind.Array)
        {
            if (expected.GetArrayLength() != actual.GetArrayLength())
                failures.Add($"#{index}: {path}.count mismatch");
            for (int i = 0; i < Math.Min(expected.GetArrayLength(), actual.GetArrayLength()); i++)
                Compare(expected[i], actual[i], $"{path}[{i}]", index, failures);
            return;
        }
        if (expected.ValueKind == JsonValueKind.Object && actual.ValueKind == JsonValueKind.Object)
        {
            foreach (var field in expected.EnumerateObject())
            {
                string next = path + "." + SafeField(field.Name);
                if (actual.TryGetProperty(field.Name, out var value))
                    Compare(field.Value, value, next, index, failures);
                else failures.Add($"#{index}: {next} missing");
            }
            foreach (var field in actual.EnumerateObject())
                if (!expected.TryGetProperty(field.Name, out _))
                    failures.Add($"#{index}: {path}.{SafeField(field.Name)} unexpected");
            return;
        }
        failures.Add($"#{index}: {path} mismatch");
    }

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
