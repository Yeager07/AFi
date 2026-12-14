using System.Globalization;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Окончательный выбор даты и времени по правилам Python-парсера.</summary>
internal static class ReceiptDateExtractor
{
    internal static string? Extract(IReadOnlyList<OcrRow>? rows, DateOnly today)
    {
        if (rows is null || rows.Count == 0) return null;
        var type = ReceiptClassifier.Classify(rows);
        if (type == ReceiptType.Form && ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type))
            return null;

        var candidates = ReceiptDateCandidateCollector.Collect(rows, type, today);
        if (candidates.Count == 0)
        {
            return type == ReceiptType.Form
                ? OrderFormDateResolver.Resolve(rows, today)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : null;
        }

        var day = candidates[0].Date;
        if (candidates.Any(c => c.Date != day)) return null;
        var clocks = candidates.Select(c => c.Clock).OfType<string>()
            .Distinct(StringComparer.Ordinal).ToArray();
        string date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return clocks.Length == 1 ? date + "T" + clocks[0] : date;
    }
}
