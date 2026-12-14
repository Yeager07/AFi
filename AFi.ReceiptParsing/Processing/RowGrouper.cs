using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Базовая группировка; восстановление маркеров и строк подключается отдельно.</summary>
internal static class RowGrouper
{
    internal static IReadOnlyList<OcrRow> GroupBase(IEnumerable<OcrBlock?>? blocks,
        double yThreshold = 15)
    {
        if (blocks is null || !double.IsFinite(yThreshold) || yThreshold < 0 || yThreshold > 1_000_000_000)
            return Array.Empty<OcrRow>();
        var clean = new List<(OcrBlock Block, double Y, double X)>();
        foreach (var block in blocks)
        {
            if (!OcrBlockValidator.IsValid(block)) continue;
            var b = block!;
            if (b.Confidence < 0.6 || b.Text.All(c => c is '#' or '*' or '.' or ' ')) continue;
            // Сохраняем исходные поля, не изменяем входные массивы.
            var copy = new OcrBlock { Text = b.Text, Confidence = b.Confidence,
                BoundingBox = (OcrPoint[])b.BoundingBox.Clone(), IntegerCoordinateMask = b.IntegerCoordinateMask };
            var g = OcrGeometry.GetBounds(copy);
            // Python 3.12+: sum использует компенсированное сложение.
            double y = PythonNumeric.SumCompensated(copy.BoundingBox.Select(p => p.Y)) / 4;
            clean.Add((copy, y, g.XMin));
        }
        var rows = new List<OcrRow>();
        var current = new List<(OcrBlock Block, double Y, double X)>();
        double currentY = 0;
        void Flush()
        {
            if (current.Count == 0) return;
            rows.Add(new OcrRow { Blocks = current.OrderBy(b => b.X).Select(b => b.Block).ToArray() });
            current.Clear();
        }
        foreach (var b in clean.OrderBy(b => b.Y))
        {
            if (current.Count > 0 && Math.Abs(b.Y - currentY) > yThreshold) Flush();
            current.Add(b);
            currentY = PythonNumeric.SumCompensated(current.Select(item => item.Y)) / current.Count;
        }
        Flush();
        return rows;
    }
}
