using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Проверка одного ответа повторного OCR по правилам Python.</summary>
internal static class DateRetryValidator
{
    // Предусловие: индекс получен от DamagedReceiptDateDetector.
    // Согласование двух проходов выполняется отдельно в DateRetryPolicy.
    internal static DateRetryAttempt Validate(IReadOnlyList<OcrRow> rows, int rowIndex,
        IReadOnlyList<(string? Text, double Confidence)>? blocks, DateOnly today)
    {
        if (blocks is null || blocks.Count == 0 || blocks.Any(b => b.Text is null ||
            !double.IsFinite(b.Confidence) || b.Confidence < 0.8 || b.Confidence > 1))
            return new("low_confidence_or_empty", null, null, null);

        string text = string.Join(" ", blocks.Select(b => ReceiptClassifier.Trim(b.Text!)));
        double confidence = blocks.Min(b => b.Confidence);
        var old = DamagedReceiptDateDetector.Parse(rows[rowIndex].Blocks[0].Text);
        var candidate = DamagedReceiptDateDetector.Parse(text);
        string? result = null;
        if (candidate.Value is DateTime value && DateOnly.FromDateTime(value) <= today &&
            candidate.Clock == old.Clock && candidate.Digits is not null && old.Digits is not null &&
            candidate.Digits.Zip(old.Digits).Count(p => p.First != p.Second) == 1)
        {
            // Подменяем только блок даты в отдельной коллекции; исходные строки не меняем.
            var trial = rows.ToArray();
            trial[rowIndex] = new OcrRow
            {
                Blocks = [rows[rowIndex].Blocks[0].CopyForProcessing(text: text)]
            };
            result = ReceiptDateExtractor.Extract(trial, today);
        }
        // В Python для распознанного текста отдельный status не записывается.
        return new(null, text, confidence, result);
    }
}
