using System.Text.Json;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Объединение позиций по правилам aggregate_duplicates из Python.</summary>
internal static class ItemAggregator
{
    internal static IReadOnlyList<ReceiptItem> AggregateDuplicates(IEnumerable<ReceiptItem> items)
    {
        var result = new List<ReceiptItem>();
        var indices = new Dictionary<(string Name, double Price), int>();
        foreach (var item in items)
        {
            var key = (PythonUnicode.Upper(ReceiptClassifier.Trim(item.Name)),
                PythonNumeric.RoundFloat(item.Price, 2));
            if (!indices.TryGetValue(key, out int index))
            {
                indices.Add(key, result.Count);
                result.Add(Copy(item, item.Quantity, item.Total, CopyFields(item)));
                continue;
            }

            var first = result[index];
            var fields = first.AdditionalFields;
            double firstRaw = first.Total, nextRaw = item.Total;
            bool hasFirstRaw = TryRawTotal(first, out firstRaw);
            bool hasNextRaw = TryRawTotal(item, out nextRaw);
            if (hasFirstRaw || hasNextRaw)
            {
                fields ??= new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                fields["total_raw"] = JsonSerializer.SerializeToElement(
                    PythonNumeric.RoundFloat(firstRaw + nextRaw, 2));
            }
            // Сложение слева направо, без округления quantity и total.
            result[index] = Copy(first, first.Quantity + item.Quantity,
                first.Total + item.Total, fields);
        }
        return result;
    }

    private static bool TryRawTotal(ReceiptItem item, out double amount)
    {
        if (item.AdditionalFields is not null &&
            item.AdditionalFields.TryGetValue("total_raw", out var raw))
        {
            amount = raw.GetDouble();
            return true;
        }
        amount = item.Total;
        return false;
    }

    private static Dictionary<string, JsonElement>? CopyFields(ReceiptItem item) =>
        item.AdditionalFields?.ToDictionary(pair => pair.Key, pair => pair.Value.Clone(), StringComparer.Ordinal);

    private static ReceiptItem Copy(ReceiptItem source, double quantity, double total,
        Dictionary<string, JsonElement>? fields) => new()
    {
        Name = source.Name,
        NameRaw = source.NameRaw,
        Quantity = quantity,
        Price = source.Price,
        Total = total,
        AdditionalFields = fields
    };
}
