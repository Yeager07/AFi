using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing;

/// <summary>Публичная точка входа для первичного парсинга чека.</summary>
public sealed class ReceiptParser : IReceiptParser
{
    public ReceiptParseResult Parse(IReadOnlyList<OcrBlock> blocks, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var rows = ReceiptParsingPipeline.Prepare(blocks);
        var type = ReceiptClassifier.Classify(rows);
        var items = ReceiptParsingPipeline.ParseStructuredItems(rows);
        var receiptTotal = ReceiptTotalResolver.FindTotal(rows,
            ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
        var total = PythonNumeric.RoundFloat(PythonNumeric.SumCompensated(items.Select(i => i.Total)), 2);

        return new ReceiptParseResult
        {
            ReceiptType = type,
            ReceiptTotal = receiptTotal,
            Total = total,
            Items = items,
            ReceiptDateTime = ReceiptDateExtractor.Extract(rows, today)
        };
    }
}
