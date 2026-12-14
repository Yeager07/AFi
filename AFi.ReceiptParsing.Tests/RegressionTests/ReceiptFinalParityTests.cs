using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class ReceiptFinalParityTests
{
    [Fact]
    public void AllFrozenDocumentsMatchPythonFinancialResults()
    {
        var root = FindFixtureRoot();
        var manifestBytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Hex(manifestBytes));
        using var manifest = JsonDocument.Parse(manifestBytes);
        var entries = manifest.RootElement.GetProperty("fixtures");
        Assert.Equal(73, entries.GetArrayLength());
        var options = ReceiptJson.CreateOptions();
        var failures = new List<string>();
        int index = 0, blocksCount = 0, itemCount = 0, matched = 0;
        foreach (var entry in entries.EnumerateArray())
        {
            index++;
            var relative = entry.GetProperty("path").GetString()!;
            Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
            var bytes = File.ReadAllBytes(Path.Combine(root, relative));
            Assert.Equal(entry.GetProperty("sha256").GetString(), Hex(bytes));
            using var doc = JsonDocument.Parse(bytes);
            var raw = doc.RootElement.GetProperty("input").GetProperty("blocks");
            var expected = doc.RootElement.GetProperty("expected");
            blocksCount += raw.GetArrayLength();
            try
            {
                var blocks = new List<OcrBlock>();
                foreach (var block in raw.EnumerateArray())
                    if (OcrBlockDecoder.TryDecode(block, out var decoded)) blocks.Add(decoded!);
                var rows = ReceiptParsingPipeline.Prepare(blocks);
                var type = ReceiptClassifier.Classify(rows);
                var items = ReceiptParsingPipeline.ParseStructuredItems(rows);
                itemCount += items.Count;
                var receiptTotal = ReceiptTotalResolver.FindTotal(rows,
                    ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
                var total = PythonNumeric.RoundFloat(PythonNumeric.SumCompensated(items.Select(i => i.Total)), 2);
                var actual = JsonSerializer.SerializeToElement(new
                {
                    receipt_type = type,
                    receipt_total = receiptTotal,
                    total,
                    items
                }, options);
                int before = failures.Count;
                foreach (var key in new[] { "receipt_type", "receipt_total", "total", "items" })
                    Compare(expected.GetProperty(key), actual.GetProperty(key), key, index, failures);
                if (before == failures.Count) matched++;
            }
            catch (Exception ex)
            {
                // Не выводим текст исключения: он может содержать реальные данные чека.
                failures.Add($"#{index}: exception {ex.GetType().Name}");
            }
        }
        Assert.True(blocksCount == 5620 && itemCount == 392 && matched == 73 && failures.Count == 0,
            $"PASS {matched}/73; blocks={blocksCount}; items={itemCount}; differences={failures.Count}"
            + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    private static void Compare(JsonElement expected, JsonElement actual, string path,
        int index, List<string> failures)
    {
        if (JsonElement.DeepEquals(expected, actual)) return;
        if (expected.ValueKind == JsonValueKind.Array && actual.ValueKind == JsonValueKind.Array)
        {
            if (expected.GetArrayLength() != actual.GetArrayLength())
                failures.Add($"#{index}: {path}.count expected={expected.GetArrayLength()} actual={actual.GetArrayLength()}");
            for (int i = 0; i < Math.Min(expected.GetArrayLength(), actual.GetArrayLength()); i++)
                Compare(expected[i], actual[i], $"{path}[{i}]", index, failures);
            return;
        }
        if (expected.ValueKind == JsonValueKind.Object && actual.ValueKind == JsonValueKind.Object)
        {
            // Список полей известен из контракта; неизвестные ключи не печатаем.
            var known = new HashSet<string>(StringComparer.Ordinal)
            {
                "name", "name_raw", "quantity", "price", "total", "total_raw", "price_raw",
                "payment_raw", "price_before_discount", "discount", "receipt_total_raw",
                "total_raw_text", "price_inferred", "ocr_price_tokens"
            };
            foreach (var field in expected.EnumerateObject())
            {
                string next = path + "." + (known.Contains(field.Name) ? field.Name : "[extra]");
                if (actual.TryGetProperty(field.Name, out var value))
                    Compare(field.Value, value, next, index, failures);
                else failures.Add($"#{index}: {next} missing");
            }
            foreach (var field in actual.EnumerateObject())
                if (!expected.TryGetProperty(field.Name, out _))
                    failures.Add($"#{index}: {path}.{(known.Contains(field.Name) ? field.Name : "[extra]")} unexpected");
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
