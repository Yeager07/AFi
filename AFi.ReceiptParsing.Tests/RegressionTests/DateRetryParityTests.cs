using System.Security.Cryptography;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.RegressionTests;

public sealed class DateRetryParityTests
{
    [Fact]
    public void Magnit2MatchesFrozenPythonRetry()
    {
        var root = FindFixtureRoot();
        var manifestBytes = File.ReadAllBytes(Path.Combine(root, "manifest.json"));
        Assert.Equal("cc5a2c0449f33def87c39d81df66de7a3cfc2c378cef7f0c76daca5de17be213", Hex(manifestBytes));
        using var manifest = JsonDocument.Parse(manifestBytes);
        var m = manifest.RootElement;
        Assert.Equal(2, m.GetProperty("schema_version").GetInt32());
        Assert.Equal("2026-12-13", m.GetProperty("as_of").GetString());
        var entries = m.GetProperty("fixtures");
        Assert.Equal(73, entries.GetArrayLength());
        var retryEntries = m.GetProperty("retry_cases");
        Assert.Equal(1, retryEntries.GetArrayLength());
        var retryEntry = retryEntries[0];
        Assert.Equal("retry/magnit_2_date_retry.json", retryEntry.GetProperty("path").GetString());
        using var retry = ReadVerified(root, retryEntry);
        var scenario = retry.RootElement;
        Assert.Equal(2, scenario.GetProperty("schema_version").GetInt32());
        Assert.Equal("magnit_2_date_retry", scenario.GetProperty("id").GetString());
        var baseEntry = Assert.Single(entries.EnumerateArray(), e =>
            e.GetProperty("path").GetString() == scenario.GetProperty("fixture_path").GetString());
        using var fixture = ReadVerified(root, baseEntry);
        var today = new DateOnly(2026, 12, 13);
        var blocks = new List<OcrBlock>();
        foreach (var raw in fixture.RootElement.GetProperty("input").GetProperty("blocks").EnumerateArray())
            if (OcrBlockDecoder.TryDecode(raw, out var decoded)) blocks.Add(decoded!);
        var rows = ReceiptParsingPipeline.Prepare(blocks);
        Assert.Null(ReceiptDateExtractor.Extract(rows, today));
        var expected = scenario.GetProperty("expected");
        int index = expected.GetProperty("row_index").GetInt32();
        Assert.InRange(index, 0, rows.Count - 1);
        Assert.Equal(index, DamagedReceiptDateDetector.FindDamagedDate(rows));
        var original = Assert.Single(rows[index].Blocks);
        Assert.True(original.Text == expected.GetProperty("raw").GetString(), "Damaged text mismatch.");
        var snapshots = rows.Select(r => r.Blocks.Select(b =>
            (Block: b, Text: b.Text, Confidence: b.Confidence, Points: b.BoundingBox.ToArray())).ToArray()).ToArray();
        var image = scenario.GetProperty("oriented_size");
        var ocr = scenario.GetProperty("ocr_size");
        var answers = scenario.GetProperty("attempts");
        Assert.Equal(2, answers.GetArrayLength());
        int iw = image[0].GetInt32(), ih = image[1].GetInt32();
        int ow = ocr[0].GetInt32(), oh = ocr[1].GetInt32();
        var calls = new List<(DateCropPlan Plan, bool Contrast)>();
        var result = DateRetryPolicy.Retry(rows, iw, ih, ow, oh, (plan, contrast) =>
        {
            int pass = calls.Count;
            calls.Add((plan, contrast));
            var answer = answers[pass];
            return new (string? Text, double Confidence)[]
            {
                (answer.GetProperty("text").GetString(), answer.GetProperty("confidence").GetDouble())
            };
        }, today);
        Assert.Equal("accepted", expected.GetProperty("status").GetString());
        Assert.Equal(expected.GetProperty("status").GetString(), result.Status);
        Assert.True(result.DateTime == expected.GetProperty("receipt_datetime").GetString(), "Retry date mismatch.");
        Assert.Equal("2026-11-08T23:14", result.DateTime);
        Assert.True(result.Raw == expected.GetProperty("raw").GetString(), "Retry raw mismatch.");
        Assert.Equal(index, result.RowIndex);
        Assert.Null(result.ErrorType);
        Assert.Equal(2, calls.Count);
        Assert.False(calls[0].Contrast);
        Assert.True(calls[1].Contrast);
        Assert.Same(calls[0].Plan, calls[1].Plan);
        var plan = calls[0].Plan;
        // Независимое вычисление параметров по формулам Python _crop.
        var pts = original.BoundingBox.Select(p => new OcrPoint(p.X * iw / ow, p.Y * ih / oh)).ToArray();
        double Dist(OcrPoint a, OcrPoint b) => double.Hypot(a.X - b.X, a.Y - b.Y);
        double width = Math.Max(Dist(pts[0], pts[1]), Dist(pts[3], pts[2]));
        double height = Math.Max(Dist(pts[0], pts[3]), Dist(pts[1], pts[2]));
        double scale = Math.Min(3, Math.Min(Math.Max(1, 96 / height), 1800 / width));
        Assert.Equal(Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.ToEven)), plan.Width);
        Assert.Equal(Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.ToEven)), plan.Height);
        Assert.Equal(new[] { pts[0], pts[3], pts[2], pts[1] }, plan.Quad.ToArray());
        Assert.Equal(12, plan.Border);
        Assert.Equal(plan.Width + 24, plan.OutputWidth);
        Assert.Equal(plan.Height + 24, plan.OutputHeight);
        Assert.True(original.BoundingBox.SequenceEqual(result.BoundingBox!), "Retry bbox mismatch.");
        Assert.Equal(2, result.Attempts.Count);
        for (int i = 0; i < 2; i++)
        {
            Assert.Null(result.Attempts[i].Status);
            Assert.True(result.Attempts[i].Text == answers[i].GetProperty("text").GetString(), "Attempt text mismatch.");
            Assert.Equal(answers[i].GetProperty("confidence").GetDouble(), result.Attempts[i].Confidence);
            Assert.True(result.Attempts[i].Candidate == result.DateTime, "Attempt candidate mismatch.");
        }
        Assert.Equal(snapshots.Length, rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            Assert.Equal(snapshots[i].Length, rows[i].Blocks.Count);
            for (int j = 0; j < rows[i].Blocks.Count; j++)
            {
                var before = snapshots[i][j]; var after = rows[i].Blocks[j];
                Assert.True(ReferenceEquals(before.Block, after), "OCR block replaced.");
                Assert.True(before.Text == after.Text, "OCR text mutated.");
                Assert.Equal(before.Confidence, after.Confidence);
                Assert.True(before.Points.SequenceEqual(after.BoundingBox), "OCR geometry mutated.");
            }
        }
        Assert.Null(ReceiptDateExtractor.Extract(rows, today));
    }

    private static JsonDocument ReadVerified(string root, JsonElement entry)
    {
        var relative = entry.GetProperty("path").GetString()!;
        Assert.False(relative.Contains("..") || relative.Contains('\\') || Path.IsPathRooted(relative));
        var bytes = File.ReadAllBytes(Path.Combine(root, relative));
        Assert.Equal(entry.GetProperty("sha256").GetString(), Hex(bytes));
        return JsonDocument.Parse(bytes);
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
