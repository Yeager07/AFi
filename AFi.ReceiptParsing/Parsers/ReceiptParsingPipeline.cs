using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Маршрутизация документов до окончательной финансовой проверки (9.9).</summary>
internal static class ReceiptParsingPipeline
{
    internal static IReadOnlyList<OcrRow> Prepare(IEnumerable<OcrBlock?>? blocks, double yThreshold = 15) =>
        ProductParsingPipeline.Prepare(blocks, OrderFormParser.RecoverOrderForm, yThreshold);

    internal static IReadOnlyList<ReceiptItem> ParseCandidates(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var type = ReceiptClassifier.Classify(rows);
        if (ReceiptPaymentAnalyzer.HasRejectedOperation(rows, type)) return [];
        // Порядок внутри каждой ветви сохранён в специализированном парсере.
        // Не объединяем результаты разных форматов и не создаём резервный товар.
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
