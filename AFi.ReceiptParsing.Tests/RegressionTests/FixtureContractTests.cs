using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class FixtureContractTests
{
    [Fact]
    public void Schema2RoundTripPreservesAllPrimaryFixtures()
    {
        var root = FindFixtureRoot();
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
        var m = manifest.RootElement;
        Assert.Equal(2, m.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", m.GetProperty("as_of").GetString());
        Assert.Equal("1fc64093bc6d04b5786867b132e92e1dfaa8e7238e3c71f9333bbbe886921085", m.GetProperty("parser_sha256").GetString());
        var options = ReceiptJson.CreateOptions();
        int count = 0, items = 0, blocks = 0, dates = 0;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in m.GetProperty("fixtures").EnumerateArray())
        {
            count++;
            // Не выводим содержимое реальных чеков при ошибке.
            var relative = entry.GetProperty("path").GetString()!;
            Assert.True(relative.StartsWith("archive/", StringComparison.Ordinal) || relative.StartsWith("phone/", StringComparison.Ordinal));
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            var bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.True(string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), entry.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase), $"Fixture hash mismatch #{count}");
            using var doc = JsonDocument.Parse(bytes);
            var f = doc.RootElement;
            Assert.Equal(2, f.GetProperty("schema_version").GetInt32());
            Assert.True(ids.Add(f.GetProperty("id").GetString()!));
            var input = f.GetProperty("input").GetProperty("blocks");
            var expected = f.GetProperty("expected");
            try
            {
                var parsedBlocks = input.Deserialize<OcrBlock[]>(options)!;
                var parsedResult = expected.Deserialize<ReceiptParseResult>(options)!;
                Assert.True(JsonParity.EqualsJson(input.GetRawText(), JsonSerializer.Serialize(parsedBlocks, options)), $"Input contract mismatch #{count}");
                Assert.True(JsonParity.EqualsJson(expected.GetRawText(), JsonSerializer.Serialize(parsedResult, options)), $"Result contract mismatch #{count}");
                blocks += parsedBlocks.Length;
                items += parsedResult.Items.Count;
                if (parsedResult.ReceiptDateTime is not null) dates++;
            }
            catch (JsonException)
            {
                throw new InvalidOperationException($"JSON contract failure in fixture #{count}.");
            }
        }
        Assert.Equal(73, count);
        Assert.Equal(5620, blocks);
        Assert.Equal(392, items);
        Assert.Equal(64, dates);
        // Повторное OCR будет отдельным replay на 9.11, здесь не запускается.
        Assert.Equal(1, m.GetProperty("retry_cases").GetArrayLength());
    }

    private static string FindFixtureRoot()
    {
        var explicitPath = Environment.GetEnvironmentVariable("AFI_FIXTURES_DIR");
        if (!string.IsNullOrWhiteSpace(explicitPath)) return Path.GetFullPath(explicitPath);
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "ocr", "fixtures_private");
            if (File.Exists(Path.Combine(candidate, "manifest.json"))) return candidate;
        }
        throw new DirectoryNotFoundException("Private schema-2 fixtures not found. Set AFI_FIXTURES_DIR or restore tests/ocr/fixtures_private.");
    }
}
