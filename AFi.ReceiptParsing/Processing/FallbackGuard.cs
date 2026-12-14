using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Резервная позиция после безрезультатного распознавания.</summary>
internal static class FallbackGuard
{
    internal static bool CanUseFallback(IReadOnlyList<OcrRow> rows, ReceiptType type)
    {
        if (ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type)) return false;
        if (type is ReceiptType.Terminal or ReceiptType.Transfer or ReceiptType.Form)
            return false;
        return type != ReceiptType.Tickets || !rows.Any(row =>
            TextNormalizer.NormalizeHeader(ReceiptClassifier.RowText(row)) == "БИЛЕТ НА АВТОБУС");
    }

    internal static IReadOnlyList<ReceiptItem> MakeFallbackItem(double? total)
    {
        if (total is not double amount || !double.IsFinite(amount) || amount <= 0)
            return [];
        return [new ReceiptItem
        {
            Name = "Чек", NameRaw = "Чек", Quantity = 1,
            Price = amount, Total = amount
        }];
    }

    // Вызывать только после успешных финансовых проверок и пустой агрегации.
    internal static IReadOnlyList<ReceiptItem> TryCreate(IReadOnlyList<OcrRow> rows, ReceiptType type)
    {
        if (!CanUseFallback(rows, type)) return [];
        var total = ReceiptTotalResolver.FindTotal(rows,
            ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
        if (total is not double amount || !ReceiptPaymentAnalyzer.FallbackFinanciallyConfirmed(
            rows, amount, ReceiptFinancialGuard.ConfirmPriceFirstPayment)) return [];
        return MakeFallbackItem(amount);
    }
}
