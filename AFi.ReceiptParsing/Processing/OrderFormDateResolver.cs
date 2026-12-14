using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Резервная дата подтверждённого оплаченного бланка заказа.</summary>
internal static class OrderFormDateResolver
{
    // Вызывать только при отсутствии допустимых кандидатов даты оплаты.
    internal static DateOnly? Resolve(IReadOnlyList<OcrRow> rows, DateOnly today)
    {
        if (ReceiptClassifier.Classify(rows) != ReceiptType.Form ||
            ReceiptPaymentAnalyzer.HasRejectedOperation(rows, ReceiptType.Form)) return null;

        var texts = rows.Select(ReceiptClassifier.RowText).ToArray();
        if (texts.Any(t => ReceiptClassifier.Search(PythonUnicode.Upper(t), @"ДАТА\s+ОПЛАТЫ")))
            return null;
        if (OrderFormParser.ParseOrderForm(rows).Count == 0 ||
            ReceiptParsingPipeline.ParseStructuredItems(rows).Count == 0) return null;

        var headers = texts.Take(10).Where(t =>
            ReceiptClassifier.Search(PythonUnicode.Upper(t), @"^БЛАНК-[З3]АКАЗ\s")).ToArray();
        if (headers.Length != 1) return null;

        var order = ReceiptClassifier.Full(headers[0],
            @"БЛАНК-[З3]АКАЗ\s+\d+-\d+-\d+\s+[ОO][ТT]\s*(.+)", true);
        if (!order.Success) return null;
        return ReceiptDatePatterns.ReadDate(ReceiptDatePatterns.FullDate.Match(order.Groups[1].Value), today);
    }
}
