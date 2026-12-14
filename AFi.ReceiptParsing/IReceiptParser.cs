using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing;

public interface IReceiptParser
{
    ReceiptParseResult Parse(IReadOnlyList<OcrBlock> blocks, DateOnly today);
}
