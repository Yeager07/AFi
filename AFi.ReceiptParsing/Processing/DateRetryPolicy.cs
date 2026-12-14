using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Два согласованных прохода повторного OCR по правилам Python.</summary>
internal static class DateRetryPolicy
{
    // Делегат выполняет QUAD-преобразование с рамкой и OCR. Второй проход
    // дополнительно применяет grayscale и autocontrast к тому же crop.
    internal static DateRetryResult Retry(IReadOnlyList<OcrRow> rows,
        int imageWidth, int imageHeight, int ocrWidth, int ocrHeight,
        Func<DateCropPlan, bool, IReadOnlyList<(string? Text, double Confidence)>?> recognize,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(recognize);
        if (ReceiptDateExtractor.Extract(rows, today) is not null ||
            DamagedReceiptDateDetector.FindDamagedDate(rows) is not int index)
            return new("not_eligible", null, null, null, null, []);

        var block = rows[index].Blocks[0];
        var bbox = Array.AsReadOnly((OcrPoint[])block.BoundingBox.Clone());
        var attempts = new List<DateRetryAttempt>();
        DateRetryResult Finish(string status, string? date = null, string? error = null) =>
            new(status, date, block.Text, index, bbox, attempts.ToArray(), error);
        try
        {
            var plan = DateCropGeometry.Calculate(imageWidth, imageHeight, ocrWidth, ocrHeight, bbox);
            foreach (bool autoContrast in new[] { false, true })
            {
                var blocks = recognize(plan, autoContrast);
                attempts.Add(DateRetryValidator.Validate(rows, index, blocks, today));
            }
            if (attempts[0].Candidate is string candidate &&
                string.Equals(candidate, attempts[1].Candidate, StringComparison.Ordinal))
                return Finish("accepted", candidate);
            return Finish("rejected");
        }
        catch (Exception ex)
        {
            return Finish("error", error: ex.GetType().Name);
        }
    }
}
