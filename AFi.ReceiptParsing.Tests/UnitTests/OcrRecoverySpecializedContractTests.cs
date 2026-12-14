using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrRecoverySpecializedContractTests
{
    // Читаем только закреплённые литералы обезличенных тестовых наборов Python.
    // Python не запускается. Неизвестная структура или изменённый набор — ошибка теста.
    private static OcrBlock[] Read(string file, string prefix, int count, uint checksum)
    {
        string? path = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "AFi", "ocr", file);
            if (File.Exists(candidate)) { path = candidate; break; }
        }
        Assert.NotNull(path);
        var source = File.ReadAllText(path).Replace("\r\n", "\n");
        int start = source.IndexOf(prefix, StringComparison.Ordinal);
        Assert.True(start >= 0, "Не найден закреплённый набор OCR.");
        start += prefix.Length;
        int end = source.IndexOf("}]", start, StringComparison.Ordinal);
        Assert.True(end >= start, "Не найден конец закреплённого набора OCR.");
        var literal = source[start..(end + 2)];
        uint hash = 2166136261u;
        foreach (char c in literal) hash = unchecked((hash ^ c) * 16777619u);
        Assert.Equal(checksum, hash);
        const string pattern = """\{'text':\s*(['"])(.*?)\1,\s*'confidence':\s*([\d.e+\-]+),\s*'bbox':\s*(\[\[.*?\]\])\s*\}""";
        var regex = new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant);
        var matches = regex.Matches(literal);
        Assert.Equal(count, matches.Count);
        Assert.Empty(Regex.Replace(regex.Replace(literal, ""), @"[\s,\[\]]", ""));
        var blocks = new List<OcrBlock>(count);
        foreach (Match match in matches)
        {
            var text = match.Groups[2].Value;
            Assert.DoesNotContain("\\", text);
            double confidence = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
            using var doc = JsonDocument.Parse(match.Groups[4].Value);
            var points = doc.RootElement.EnumerateArray().Select(p => new OcrPoint(p[0].GetInt32(), p[1].GetInt32())).ToArray();
            Assert.Equal(4, points.Length);
            blocks.Add(new OcrBlock { Text = text, Confidence = confidence, BoundingBox = points, IntegerCoordinateMask = 255 });
        }
        return blocks.ToArray();
    }
    private static OcrBlock[] Phone1() => Read("test_order_form_phone.py", "PHONE1 = ", 102, 0x23095dbau);
    private static OcrBlock[] Phone2() => Read("test_order_form_phone.py", "PHONE2 = ", 128, 0x971ffb82u);
    private static OcrBlock[] Discount() => Read("test_weak_discount_blocks.py", "FIXTURES = {1: ", 78, 0xd017e95eu);
    private static OcrBlock[] Standard() => Read("test_standard_table_recovery.py", "FIXTURES = [", 47, 0xfa6a27a0u);
    private static double Y(OcrBlock b) => b.BoundingBox.Average(p => p.Y);
    private static OcrBlock Change(OcrBlock b, OcrPoint[]? bbox = null, string? text = null, double? confidence = null) => new()
    {
        Text = text ?? b.Text, Confidence = confidence ?? b.Confidence,
        BoundingBox = (OcrPoint[])(bbox ?? b.BoundingBox).Clone(), IntegerCoordinateMask = b.IntegerCoordinateMask
    };
    private static IReadOnlyList<ReceiptItem> Items(IEnumerable<OcrBlock> blocks) =>
        ReceiptParsingPipeline.ParseStructuredItems(ReceiptParsingPipeline.Prepare(blocks));
    private static OcrRow Row(params OcrBlock[] blocks) => new() { Blocks = blocks };
    private static IReadOnlyList<OcrRow> RecoverDiscountNames(IReadOnlyList<OcrRow> rows, IReadOnlyList<OcrBlock> weak) =>
        WeakNameRecovery.RecoverWeakProductNames(rows, weak, PurchaseQuantityParser.PurchaseQuantity,
            s => ReceiptAmounts.ExtractPrices(s), ProductParsingPipeline.ParseTable);
    private static IReadOnlyList<ReceiptItem> RecoverStandard(IReadOnlyList<OcrRow> rows, IReadOnlyList<OcrBlock> weak) =>
        DamagedTableRecovery.RecoverStandardTable(rows, weak, ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax);

    [Fact]
    public void FormPaymentWrongColumn()
    {
        foreach (var (blocks, count, total) in new[] { (Phone1(), 6, 2072m), (Phone2(), 7, 989m) })
        {
            var baseline = Items(blocks);
            Assert.Equal(count, baseline.Count);
            Assert.Equal(total, baseline.Sum(i => (decimal)i.Total));
            var marker = Assert.Single(blocks, b => TextNormalizer.NormalizeHeader(b.Text) == "ОПЛАТЫ");
            var changed = blocks.Select(b => Y(b) > Y(marker) && b.Text.Length > 0 && b.Text.All(char.IsDigit)
                ? Change(b, b.BoundingBox.Select(p => new OcrPoint(p.X - 250, p.Y)).ToArray()) : b).ToArray();
            Assert.Contains(changed.Zip(blocks), pair => !ReferenceEquals(pair.First, pair.Second));
            Assert.Empty(Items(changed));
        }
    }

    [Fact]
    public void FormWeakNegativeStatus()
    {
        var blocks = Phone1();
        Assert.Equal(6, Items(blocks).Count);
        var status = Assert.Single(blocks, b => b.Text == "Оплачн");
        Assert.Empty(Items(blocks.Append(Change(status, text: "НЕ ОПЛАЧЕН", confidence: .45))));
    }

    [Fact]
    public void DiscountWeakNameCannotBeUsedTwice()
    {
        var blocks = Discount();
        var rows = ReceiptParsingPipeline.Prepare(blocks).ToArray();
        var indices = Enumerable.Range(0, rows.Length).Where(i => rows[i].Blocks.Any(b => b.NameRecovered)).ToArray();
        Assert.Equal(2, indices.Length);
        foreach (int i in indices) rows[i] = Row(rows[i].Blocks.Where(b => !b.NameRecovered).ToArray());
        var first = Assert.Single(rows[indices[0]].Blocks);
        var second = Assert.Single(rows[indices[1]].Blocks);
        rows[indices[1]] = Row(Change(second, first.BoundingBox));
        var weak = blocks.Where(b => b.Text == "Огурцы").ToArray();
        Assert.Single(weak);
        // В обеих строках один и тот же слабый блок геометрически допустим.
        // Независимые расчёты строк сохранены. Повторное использование запрещено.
        var result = RecoverDiscountNames(rows, weak);
        Assert.Same(rows, result);
        Assert.DoesNotContain(result.SelectMany(r => r.Blocks), b => b.NameRecovered);
    }

    [Fact]
    public void StandardTableWeakNameCannotBeUsedTwice()
    {
        var blocks = Standard();
        var rows = ReceiptParsingPipeline.Prepare(blocks).ToArray();
        var weak = blocks.Where(b => b.Confidence >= .5 && b.Confidence < .6).ToArray();
        Assert.NotEmpty(RecoverStandard(rows, weak));
        var first = rows[2].Blocks[0];
        Assert.True(rows[4].Blocks.Count >= 2);
        var second = rows[4].Blocks.Skip(1).ToArray();
        second[0] = Change(second[0], first.BoundingBox);
        rows[4] = Row(second);
        Assert.Empty(RecoverStandard(rows, weak));
    }
}
