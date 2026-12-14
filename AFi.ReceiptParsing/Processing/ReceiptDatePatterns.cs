using System.Globalization;
using System.Text.RegularExpressions;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Форматы календарной даты и времени стабильного Python-парсера.</summary>
internal static class ReceiptDatePatterns
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static readonly string[] Months = "января февраля марта апреля мая июня июля августа сентября октября ноября декабря".Split(' ');
    private static Regex Rx(string pattern) => new(pattern.Replace(@"\s", Space), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private const string DatePattern = @"(?<![\d./-])(?:(?<iso_year>20\d{2})-(?<iso_month>\d{2})-(?<iso_day>\d{2})|(?<day>\d{1,2})\s*(?<sep>[./-])\s*(?<month>\d{1,2})\s*\k<sep>\s*(?<year>20\d{2}|\d{2})|(?<word_day>\d{1,2})\s+(?<word_month>января|февраля|марта|апреля|мая|июня|июля|августа|сентября|октября|ноября|декабря)\s+(?<word_year>20\d{2}))(?![\d./-])";
    internal static readonly Regex Date = Rx(DatePattern);
    internal static readonly Regex FullDate = Rx(@"\A(?:" + DatePattern + @")\z");
    internal static readonly Regex Time = Rx(@"^\s*(?:T\s*|ВРЕМЯ\s*[:=]?\s*)?(\d{1,2}):(\d{2})(?::(\d{2}))?(?![\d:])");
    internal static readonly Regex SplitTime = Rx(@"\A(?:ВРЕМЯ\s*[:=]?\s*)?\d{1,2}:\d{2}(?::\d{2})?\z");

    private static int Number(string value) => (int)PythonNumeric.ParseFloat(value);
    private static string First(Match match, params string[] groups) => groups.Select(g => match.Groups[g].Value).First(v => v.Length > 0);

    internal static DateOnly? ReadDate(Match match, DateOnly today)
    {
        if (!match.Success) return null;
        int year = Number(First(match, "iso_year", "year", "word_year"));
        if (year < 100) year += 2000;
        int month = match.Groups["word_month"].Success
            ? Array.FindIndex(Months, m => string.Equals(m, match.Groups["word_month"].Value, StringComparison.OrdinalIgnoreCase)) + 1
            : Number(First(match, "iso_month", "month"));
        int day = Number(First(match, "iso_day", "day", "word_day"));
        if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
        var date = new DateOnly(year, month, day);
        return date <= today ? date : null;
    }

    internal static string? ReadClock(Match match)
    {
        if (!match.Success) return null;
        int hour = Number(match.Groups[1].Value), minute = Number(match.Groups[2].Value);
        int second = match.Groups[3].Success ? Number(match.Groups[3].Value) : 0;
        if (hour > 23 || minute > 59 || second > 59) return null;
        // Python сохраняет исходные цифры минут и секунд, нормализуя только часы.
        return hour.ToString("D2", CultureInfo.InvariantCulture) + ":" + match.Groups[2].Value
            + (match.Groups[3].Success ? ":" + match.Groups[3].Value : "");
    }
}
