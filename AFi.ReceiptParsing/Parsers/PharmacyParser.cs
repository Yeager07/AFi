using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Аптечный формат: номер и название, затем строка количества и цены.</summary>
internal static class PharmacyParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static readonly Regex NamePattern = new(@"^" + Space + @"*(\d+)\)" + Space + @"*(.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex PricePattern = new(@"(\d+[.,]?\d*)" + Space + @"*[*]" + Space + @"*(\d+\.\d{2})", RegexOptions.CultureInvariant);

    // Предварительные позиции; окончательная финансовая проверка выполняется в 9.9.
    internal static IReadOnlyList<ReceiptItem> ParsePharmacy(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var items = new List<ReceiptItem>();
        string? pendingName = null;
        foreach (var row in rows)
        {
            string raw = string.Join(" ", row.Blocks.Select(b => b.Text));
            string normalized = TextNormalizer.NormalizeOcr(raw);
            var name = NamePattern.Match(normalized);
            if (name.Success)
            {
                pendingName = TextNormalizer.CleanEdges(name.Groups[2].Value);
                continue;
            }
            if (string.IsNullOrEmpty(pendingName) ||
                (!TextNormalizer.NormalizeHeader(raw).Contains("ЦЕНА", StringComparison.Ordinal) && !raw.Contains('=')))
                continue;
            var priceMatch = PricePattern.Match(normalized);
            if (!priceMatch.Success) continue;
            double quantity, price;
            try
            {
                quantity = PythonNumeric.ParseFloat(priceMatch.Groups[1].Value.Replace(',', '.'));
                price = PythonNumeric.ParseFloat(priceMatch.Groups[2].Value);
            }
            catch (FormatException) { continue; }
            catch (OverflowException) { continue; }
            double total = price * quantity;
            // Неконечные значения не передаются в финансовый результат.
            if (!double.IsFinite(quantity) || !double.IsFinite(price) || !double.IsFinite(total)) return [];
            items.Add(new ReceiptItem
            {
                Name = ReceiptNameCorrector.FixName(pendingName), NameRaw = pendingName,
                Quantity = quantity, Price = price, Total = total
            });
            pendingName = null;
        }
        return items;
    }
}
