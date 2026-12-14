using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Результат и диагностика повторного распознавания даты.</summary>
internal sealed record DateRetryResult(string Status, string? DateTime, string? Raw,
    int? RowIndex, IReadOnlyList<OcrPoint>? BoundingBox,
    IReadOnlyList<DateRetryAttempt> Attempts, string? ErrorType = null);
