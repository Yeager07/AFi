using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Определение итога в порядке стабильного Python find_total.</summary>
internal static class ReceiptTotalResolver
{
    private static string Raw(OcrRow row) => string.Join(" ", row.Blocks.Select(b => b.Text));

    // Подтверждения специальных форматов обязательны. Они не должны рекурсивно
    // вызывать FindTotal: ожидаемая сумма для формата цена * количество передаётся явно.
    internal static (double? Amount, string? Line) FindTotal(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>, decimal, bool> confirmPriceFirst,
        Func<IReadOnlyList<OcrRow>, bool> confirmInlineTax)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(confirmPriceFirst);
        ArgumentNullException.ThrowIfNull(confirmInlineTax);
        try
        {
            var result = Resolve(rows, confirmPriceFirst, confirmInlineTax);
            return result.Amount is double amount && !double.IsFinite(amount) ? (null, null) : result;
        }
        catch (OverflowException) { return (null, null); }
        catch (FormatException) { return (null, null); }
    }

    private static (double? Amount, string? Line) Resolve(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>, decimal, bool> confirmPriceFirst,
        Func<IReadOnlyList<OcrRow>, bool> confirmInlineTax)
    {
        var explicitTotals = ReceiptAmounts.ExplicitTotals(rows, confirmPriceFirst, confirmInlineTax);
        if ((explicitTotals.Count > 0 && (explicitTotals.Min() < 0 || explicitTotals.Distinct().Count() > 1))
            || ReceiptAmounts.HasAmbiguousTotalRow(rows)) return (null, null);
        if (explicitTotals.Count > 0 && explicitTotals[0] == 0) return (0d, "ИТОГ 0");
        var discounted = DiscountTotalRecovery.ParseDiscountProducts(rows);
        if (discounted.Count > 0) return (discounted[0].Total, "ИТОГ (подтверждён скидкой)");

        double? best = null;
        string? source = null;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string text = Raw(row);
            if (!TotalRowRecovery.IsTotalRow(text)) continue;
            var confirmed = row.Blocks.Where(b => b.MarkerRecovered && b.ConfirmedTotal.HasValue)
                .Select(b => b.ConfirmedTotal!.Value).ToArray();
            if (confirmed.Length == 1)
            {
                best = confirmed[0]; source = text; continue;
            }
            var exact = ReceiptAmounts.MatchExactTotal(ReceiptClassifier.Trim(TextNormalizer.NormalizeHeader(text)));
            IReadOnlyList<double> prices = exact.Success
                ? new[] { PythonNumeric.FloatFromDecimal(Math.Abs(ReceiptAmounts.ParseExactAmount(exact.Groups[1].Value))) }
                : ReceiptAmounts.ExtractPrices(text, allowInteger: true);
            if (prices.Count == 0)
            {
                foreach (int offset in new[] { -1, 1, -2, 2 })
                {
                    int j = i + offset;
                    if (j < 0 || j >= rows.Count) continue;
                    string neighbor = Raw(rows[j]);
                    if (!ReceiptAmounts.IsCleanNumberRow(neighbor)) continue;
                    prices = ReceiptAmounts.ExtractPrices(neighbor, allowInteger: true);
                    if (prices.Count > 0) break;
                }
            }
            if (prices.Count == 0) continue;
            best = prices.Max(); source = text;
        }
        if (best is null)
        {
            var recovered = TotalRowRecovery.RecoverTaxMergedTotal(rows);
            if (recovered.Amount.HasValue) return recovered;
            var type = ReceiptClassifier.Classify(rows);
            if (type is ReceiptType.Transfer or ReceiptType.Terminal)
                return ReceiptPaymentAnalyzer.FindPaymentTotal(rows, type);
            if (type == ReceiptType.Products)
            {
                var payment = ReceiptPaymentAnalyzer.ConfirmedProductPayment(rows);
                return (payment.Amount, payment.Line);
            }
        }
        return (best, source);
    }
}
