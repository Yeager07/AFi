using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Проверка исходных финансовых значений: _has_invalid_purchase_values.</summary>
internal static class PurchaseFinancialGuard
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string pattern, bool ignoreCase = false) =>
        new(pattern.Replace(@"\s", Space), RegexOptions.CultureInvariant |
            (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));

    private static readonly Regex ProductPrice = Rx(@"(\d+\.\d{1,2})(?![.,\d])(?!\s*(?:КГ|KГ|KΓ|KG|ГР|Г|G|МЛ|ML|Л|L)(?![\w]))", true);
    private static readonly Regex MinusBefore = Rx(@"[−–-]\s*$");
    private static readonly Regex SignedAmount = Rx(@"(?<![\w.,])[−–-]\s*\d+[.,]\d{1,2}(?![\d.,])");
    private static readonly Regex Calculation = Rx(@"(?<![\w.,])([−–-]?\d+(?:[.,]\d{1,3})?)\s*[*XХ×]\s*([−–-]?\d+[.,]\d{1,2})(?![\d.,])", true);
    private static readonly Regex TicketLine = Rx(@"^\s*(\d+)\.\s+(.+)$");
    private static readonly Regex PriceFirst = Rx(@"(?<![\w.,])([−–-]?\s*\d+[.,]\d{2})\s*\*\s*([−–-]?\s*\d+)\s*(?:Ш[ТT]|[WM][ТTR])\.?\s*[=-]", true);
    private static readonly string[] ZoneEndMarkers =
    [
        "ИТОГ", "ИТОГО", "МТОГ", "НТОГ", "К ОПЛАТЕ",
        "БЕЗНАЛ", "НАЛИЧ", "ПОЛУЧЕНО", "СДАЧА",
        "СУММА(РУБ)", "СУММА РУБ", "CYMMA РУБ",
        "КАССИР", "СНО:", "ФП:", "ФД:", "ФН:"
    ];

    internal static bool HasInvalidPurchaseValues(IReadOnlyList<OcrRow> rows, ReceiptType receiptType)
    {
        bool inZone = false;
        foreach (var row in rows)
        {
            string text = TextNormalizer.NormalizeOcr(ReceiptClassifier.RowText(row));
            string upper = TextNormalizer.NormalizeHeader(text);
            if (TotalMarkerRecovery.IsProductZoneHeader(text))
                inZone = true;
            else if (ZoneEndMarkers.Any(marker => upper.Contains(marker, StringComparison.Ordinal)))
                inZone = false;
            else if (inZone && !ProductRowParser.ShouldSkipRow(upper))
            {
                foreach (Match match in ProductPrice.Matches(text))
                    if (MinusBefore.IsMatch(text[..match.Index])) return true;
            }

            if (receiptType is ReceiptType.Pharmacy or ReceiptType.Tickets)
            {
                var calc = Calculation.Match(text);
                if (calc.Success &&
                    (ReceiptAmounts.ParseExactAmount(calc.Groups[1].Value) <= 0 ||
                     ReceiptAmounts.ParseExactAmount(calc.Groups[2].Value) < 0 ||
                     SignedAmount.IsMatch(text[(calc.Index + calc.Length)..])))
                    return true;
                if (receiptType == ReceiptType.Tickets && TicketLine.IsMatch(text) && SignedAmount.IsMatch(text))
                    return true;
            }

            // Дефис после единицы измерения может быть разделителем стоимости.
            var priceFirst = PriceFirst.Match(text);
            if (priceFirst.Success &&
                (ReceiptAmounts.ParseExactAmount(priceFirst.Groups[1].Value) < 0 ||
                 ReceiptAmounts.ParseExactAmount(priceFirst.Groups[2].Value) <= 0))
                return true;

            foreach (Match match in PurchaseQuantityParser.RawMatches(text))
            {
                if (match.Groups["mult"].Length == 0) continue;
                if (MinusBefore.IsMatch(text[..match.Index])) return true;
                decimal quantity = PythonNumeric.ParseDecimal(
                    PurchaseQuantityParser.NormalizeQuantityToken(match.Groups["num"].Value));
                if (quantity <= 0 || SignedAmount.IsMatch(text[(match.Index + match.Length)..]))
                    return true;
            }
        }
        return false;
    }
}
