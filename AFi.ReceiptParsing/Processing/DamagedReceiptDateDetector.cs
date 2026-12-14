using System.Globalization;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Строгий формат и поиск повреждённой даты для повторного OCR.</summary>
internal static class DamagedReceiptDateDetector
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static readonly Regex DateLine = new(
        @"\A(\d{2})\.(\d{2})\.(\d{2}|20\d{2})" + Space + @"+(\d{2}:\d{2}(?::\d{2})?)\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex Register = new(
        @"\A[РP][НH]" + Space + @"*[КK][КK][ТT]" + Space + @"*\d{8,}\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Сохраняем исходные цифры и время даже при невозможной календарной дате.
    // datetime.fromisoformat в Python принимает только ASCII-цифры.
    internal static (string? Digits, string? Clock, DateTime? Value) Parse(string text)
    {
        var match = DateLine.Match(ReceiptClassifier.Trim(text));
        if (!match.Success) return (null, null, null);
        string day = match.Groups[1].Value, month = match.Groups[2].Value;
        string year = match.Groups[3].Value, clock = match.Groups[4].Value;
        if (year.Length == 2) year = "20" + year;
        string digits = day + month + year;
        string iso = year + "-" + month + "-" + day + "T" + clock;
        DateTime? value = null;
        if (digits.All(IsAsciiDigit) && IsValidClock(clock) &&
            DateTime.TryParseExact(iso, clock.Length == 5 ? "yyyy-MM-dd'T'HH:mm" : "yyyy-MM-dd'T'HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            value = parsed;
        return (digits, clock, value);
    }

    private static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';

    private static bool IsValidClock(string clock) =>
        clock.All(c => c == ':' || IsAsciiDigit(c)) &&
        TimeOnly.TryParseExact(clock, clock.Length == 5 ? "HH:mm" : "HH:mm:ss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    internal static int? FindDamagedDate(IReadOnlyList<OcrRow> rows)
    {
        if (ReceiptClassifier.Classify(rows) != ReceiptType.Products) return null;
        var texts = rows.Select(ReceiptClassifier.RowText).ToArray();
        int? found = null;
        for (int i = 1; i < rows.Count; i++)
        {
            if (rows[i].Blocks.Count != 1 || !Register.IsMatch(texts[i - 1])) continue;
            var (digits, clock, value) = Parse(texts[i]);
            if (digits is null || value is not null || clock is null || !IsValidClock(clock)) continue;
            if (found.HasValue) return null;
            found = i;
        }
        if (found is not int index) return null;
        for (int i = 0; i < texts.Length; i++)
            if (i != index && ReceiptDatePatterns.Date.IsMatch(texts[i])) return null;
        return index;
    }
}
