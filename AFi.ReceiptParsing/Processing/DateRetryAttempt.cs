namespace AFi.ReceiptParsing.Processing;

/// <summary>Диагностика одного прохода OCR и его контекстно проверенный кандидат.</summary>
internal sealed record DateRetryAttempt(string? Status, string? Text, double? Confidence, string? Candidate);
