using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Извлечение денежных значений и явных итогов стабильного Python.</summary>
internal static class ReceiptAmounts
{
    private const string TotalLabel = @"(?:ИТОГО?\s+(?:К\s+)?ОПЛАТЕ|ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)";
    private const string ExactPattern = TotalLabel + @"\s*[:=.]?\s*([−–-]?\s*\d+(?:[.,]\d{1,2})?)\s*(?:₽|РУБ\.?|Р\.?)?";
    private const RegexOptions Options = RegexOptions.CultureInvariant;

    internal static IReadOnlyList<double> ExtractPrices(string text, bool allowInteger = false)
    {
        var normalized = TextNormalizer.NormalizeOcr(text);
        var prices = Regex.Matches(normalized, @"(\d+\.\d{1,2})(?![.,\d])", Options)
            .Select(m => PythonNumeric.ParseFloat(m.Groups[1].Value)).ToList();
        if (prices.Count == 0 && allowInteger)
        {
            foreach (Match m in Regex.Matches(normalized, @"(?<!\d)(\d{3,5})(?!\d)", Options))
            {
                double value = PythonNumeric.ParseFloat(m.Groups[1].Value);
                if (value >= 100) { prices.Add(value); break; }
            }
        }
        return prices;
    }

    internal static bool IsCleanNumberRow(string text)
    {
        var stripped = text.Trim(' ', ':', '*', '.', ',', ';', '=');
        var points = PythonUnicode.CodePoints(stripped);
        // Python str.isdigit() также принимает цифры надстрочного индекса.
        return points.Length is > 0 and <= 15 && points.All(c =>
            c is ' ' or '.' or ',' || IsPythonDigit(c));
    }

    private static bool IsPythonDigit(int c) => PythonUnicode.IsDigit(c) ||
        DigitOnlyRanges.Any(r => c >= r.First && c <= r.Last);

    // Python re \d соответствует decimal digits, str.isdigit — более широкому набору.
    private static readonly (int First,int Last)[] DigitOnlyRanges =
    [
        (0xB2,0xB3),
        (0xB9,0xB9),
        (0x1369,0x1371),
        (0x19DA,0x19DA),
        (0x2070,0x2070),
        (0x2074,0x2079),
        (0x2080,0x2089),
        (0x2460,0x2468),
        (0x2474,0x247C),
        (0x2488,0x2490),
        (0x24EA,0x24EA),
        (0x24F5,0x24FD),
        (0x24FF,0x24FF),
        (0x2776,0x277E),
        (0x2780,0x2788),
        (0x278A,0x2792),
        (0x10A40,0x10A43),
        (0x10E60,0x10E68),
        (0x11052,0x1105A),
        (0x1F100,0x1F10A)
    ];

    internal static decimal ParseExactAmount(string token)
    {
        string raw = string.Concat(token.Where(c => !PythonUnicode.IsSpace(c)))
            .Replace('−', '-').Replace('–', '-').Replace(',', '.');
        return PythonNumeric.ParseDecimal(raw);
    }

    internal static Match MatchExactTotal(string normalizedLine) =>
        ReceiptClassifier.Full(normalizedLine, ExactPattern, true);

    // Обязательные подтверждения специальных форматов. Делегаты не должны
    // вызывать общий FindTotal рекурсивно: ожидаемая сумма передаётся явно.
    internal static IReadOnlyList<decimal> ExplicitTotals(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,decimal,bool> confirmPriceFirst,
        Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax)
    {
        ArgumentNullException.ThrowIfNull(confirmPriceFirst);
        ArgumentNullException.ThrowIfNull(confirmInlineTax);
        var lines = rows.Select(ReceiptClassifier.RowText).ToArray();
        var values = new List<decimal>();
        for (int i = 0; i < lines.Length; i++)
        {
            var normalized = TextNormalizer.NormalizeHeader(lines[i]);
            var match = MatchExactTotal(normalized);
            if (!match.Success && i + 1 < lines.Length &&
                ReceiptClassifier.Full(normalized, TotalLabel + @"[:. ]*").Success)
            {
                var neighbor = ReceiptClassifier.Trim(lines[i+1]);
                if (ReceiptClassifier.Full(neighbor, @"[−–-]?\s*\d+(?:[.,]\d{1,2})?").Success)
                    match = MatchExactTotal(normalized + " " + neighbor);
            }
            if (!match.Success) continue;
            var token = match.Groups[1].Value;
            var amount = ParseExactAmount(token);
            if (amount < 0 && token.Contains('-') &&
                (confirmPriceFirst(rows,-amount) ||
                 (ReceiptClassifier.Search(normalized,@"^ИТОГО?\s+(?:К\s+)?ОПЛАТЕ") && confirmInlineTax(rows))))
                amount = -amount;
            values.Add(amount);
        }
        return values;
    }

    internal static bool HasAmbiguousTotalRow(IReadOnlyList<OcrRow> rows)
    {
        foreach (var row in rows)
        {
            var match = ReceiptClassifier.Full(TextNormalizer.NormalizeHeader(ReceiptClassifier.RowText(row)),
                TotalLabel + @"[:.= ]+((?:\d+[.,]\d{1,2}\s+)+\d+[.,]\d{1,2})");
            if (!match.Success) continue;
            var tokens = match.Groups[1].Value.Split(SpaceCharacters,StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Select(ParseExactAmount).Distinct().Count() > 1) return true;
        }
        return false;
    }

    private static readonly char[] SpaceCharacters = Enumerable.Range(0,65536)
        .Where(PythonUnicode.IsSpace).Select(i => (char)i).ToArray();
}
