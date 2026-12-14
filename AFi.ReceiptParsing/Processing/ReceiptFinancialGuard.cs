using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Финансовые проверки до и после выбора товарной ветви.</summary>
internal static class ReceiptFinancialGuard
{
    private static bool IsRetail(ReceiptType type) => type is ReceiptType.Products
        or ReceiptType.Pharmacy or ReceiptType.Fastfood or ReceiptType.Tickets;

    private static IReadOnlyList<decimal> ExplicitTotals(IReadOnlyList<OcrRow> rows) =>
        ReceiptAmounts.ExplicitTotals(rows, ProductParsingPipeline.ConfirmPriceFirst,
            InlineTaxProductParser.ConfirmInlineTax);

    internal static bool ConfirmPriceFirstPayment(IReadOnlyList<OcrRow> rows) =>
        PriceFirstProductParser.ParsePriceFirstProducts(rows,
            InlineTaxProductParser.ConfirmInlineTax).Count > 0;

    internal static bool AllowsInput(IReadOnlyList<OcrRow> rows, ReceiptType type)
    {
        if (!IsRetail(type) && type != ReceiptType.Unknown) return true;
        try
        {
            var totals = ExplicitTotals(rows);
            return !(totals.Count > 0 && (totals.Min() < 0 || totals.Distinct().Count() > 1))
                && !ReceiptAmounts.HasAmbiguousTotalRow(rows)
                && !PurchaseFinancialGuard.HasInvalidPurchaseValues(rows, type);
        }
        catch (OverflowException) { return false; }
        catch (FormatException) { return false; }
    }

    internal static bool AllowsCandidates(IReadOnlyList<OcrRow> rows, ReceiptType type,
        IReadOnlyList<ReceiptItem> items)
    {
        if (!FinancialItemValidator.AreValid(items)) return false;
        if (items.Count == 0) return true;
        try
        {
            var totals = ExplicitTotals(rows);
            if (totals.Count > 0 && totals.All(x => x == 0) && items.Any(i => i.Total > 0))
                return false;
            if (!IsRetail(type)) return true;
            var total = ReceiptTotalResolver.FindTotal(rows, ProductParsingPipeline.ConfirmPriceFirst,
                InlineTaxProductParser.ConfirmInlineTax).Amount;
            if (total is null || !ReceiptPaymentAnalyzer.RetailPaymentConflict(rows, total.Value,
                ConfirmPriceFirstPayment)) return true;
            // Сравниваем содержимое позиций, а не ссылки на объекты.
            return type == ReceiptType.Products &&
                items.Any(i => i.AdditionalFields?.ContainsKey("payment_raw") == true) &&
                (SameItems(items, InlineTaxProductParser.ParseInlineTaxProducts(rows)) ||
                 SameItems(items, DiscountTotalRecovery.ParseDiscountProducts(rows)));
        }
        catch (OverflowException) { return false; }
        catch (FormatException) { return false; }
    }

    internal static bool SameItems(IReadOnlyList<ReceiptItem> left, IReadOnlyList<ReceiptItem> right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            var a = left[i]; var b = right[i];
            if (a.Name != b.Name || a.NameRaw != b.NameRaw || a.Quantity != b.Quantity ||
                a.Price != b.Price || a.Total != b.Total) return false;
            if ((a.AdditionalFields?.Count ?? 0) != (b.AdditionalFields?.Count ?? 0)) return false;
            if (a.AdditionalFields is null) continue;
            foreach (var (key, value) in a.AdditionalFields)
                if (b.AdditionalFields is null || !b.AdditionalFields.TryGetValue(key, out var other) ||
                    !JsonElement.DeepEquals(value, other)) return false;
        }
        return true;
    }
}
