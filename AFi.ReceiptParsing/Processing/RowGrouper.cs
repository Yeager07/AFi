using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Базовая группировка; восстановление маркеров и строк подключается отдельно.</summary>
internal static class RowGrouper
{
    internal static IReadOnlyList<OcrRow> GroupBase(IEnumerable<OcrBlock?>? blocks,
        double yThreshold = 15) => GroupCore(blocks, yThreshold, false);

    internal static IReadOnlyList<OcrRow> GroupWithTotalRecovery(IEnumerable<OcrBlock?>? blocks,
        double yThreshold = 15) => GroupCore(blocks, yThreshold, true);

    private static IReadOnlyList<OcrRow> GroupCore(IEnumerable<OcrBlock?>? blocks, double yThreshold, bool recover)
    {
        if (blocks is null || !double.IsFinite(yThreshold) || yThreshold < 0 || yThreshold > 1_000_000_000)
            return Array.Empty<OcrRow>();
        var clean = new List<(OcrBlock Block, double Y, double X)>();
        var validated = new List<OcrBlock>();
        foreach (var block in blocks)
        {
            if (!OcrBlockValidator.IsValid(block)) continue;
            var b = block!;
            // Сохраняем исходные поля, не изменяем входные массивы.
            var copy = new OcrBlock { Text = b.Text, Confidence = b.Confidence,
                BoundingBox = (OcrPoint[])b.BoundingBox.Clone(), IntegerCoordinateMask = b.IntegerCoordinateMask };
            validated.Add(copy);
        }
        IReadOnlyList<OcrBlock> prepared = recover ? TotalMarkerRecovery.RepairWeakTotalBlocks(
            TotalMarkerRecovery.RepairFiscalTotalBlocks(validated)) : validated;
        foreach (var copy in prepared)
        {
            if ((copy.Confidence < 0.6 && !copy.MarkerRecovered) || copy.Text.All(c => c is '#' or '*' or '.' or ' ')) continue;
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
