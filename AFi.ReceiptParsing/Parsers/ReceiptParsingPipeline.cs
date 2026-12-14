using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Маршрутизация и окончательная финансовая обработка документов.</summary>
internal static class ReceiptParsingPipeline
{
    internal static IReadOnlyList<OcrRow> Prepare(IEnumerable<OcrBlock?>? blocks, double yThreshold = 15) =>
        ProductParsingPipeline.Prepare(blocks, OrderFormParser.RecoverOrderForm, yThreshold);

    internal static IReadOnlyList<ReceiptItem> ParseCandidates(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var type = ReceiptClassifier.Classify(rows);
        if (ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type)) return [];
        return RouteCandidates(rows, type);
    }

    internal static IReadOnlyList<ReceiptItem> ParseStructuredItems(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var type = ReceiptClassifier.Classify(rows);
        if (ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type)) return [];
        if (!ReceiptFinancialGuard.AllowsInput(rows, type)) return [];

        var items = RouteCandidates(rows, type);
        if (!ReceiptFinancialGuard.AllowsCandidates(rows, type, items)) return [];

        items = ItemAggregator.AggregateDuplicates(items);
        if (!FinancialItemValidator.AreValid(items)) return [];

        return items.Count == 0 ? FallbackGuard.TryCreate(rows, type) : items;
    }

    private static IReadOnlyList<ReceiptItem> RouteCandidates(IReadOnlyList<OcrRow> rows, ReceiptType type)
    {
        // Порядок внутри каждой ветви сохранён в специализированном парсере.
        return type switch
        {
            ReceiptType.Products => ProductParsingPipeline.ParseProductCandidates(rows),
            ReceiptType.Pharmacy => PharmacyParser.ParsePharmacy(rows),
            ReceiptType.Tickets => TicketParser.ParseTicketCandidates(rows),
            ReceiptType.Fastfood => FastFoodParser.ParseFastFoodCandidates(rows),
            ReceiptType.Form => OrderFormParser.ParseOrderForm(rows),
            ReceiptType.Terminal => OperationParser.ParseTerminalPayment(rows),
            ReceiptType.Transfer => OperationParser.ParseBankTransfer(rows),
            _ => []
        };
    }
}
