using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Границы и центр вершин OCR-блока, без исправления геометрии.</summary>
internal readonly record struct OcrBounds(double XMin, double YMin, double XMax, double YMax,
    double XCenter, double YCenter)
{
    public double Width => XMax - XMin;
    public double Height => YMax - YMin;
}

internal static class OcrGeometry
{
    // Предусловие: блок уже прошёл OcrBlockValidator. Центр — среднее
    // четырёх вершин, а не середина ограничивающего прямоугольника.
    internal static OcrBounds GetBounds(OcrBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var points = block.BoundingBox;
        if (points is null || points.Length != 4)
            throw new ArgumentException("Expected four OCR points.", nameof(block));
        double xmin = points[0].X, xmax = xmin, ymin = points[0].Y, ymax = ymin;
        double sx = 0, sy = 0;
        foreach (var p in points)
        {
            xmin = Math.Min(xmin, p.X); xmax = Math.Max(xmax, p.X);
            ymin = Math.Min(ymin, p.Y); ymax = Math.Max(ymax, p.Y);
            sx += p.X; sy += p.Y;
        }
        return new(xmin, ymin, xmax, ymax, sx / 4, sy / 4);
    }

    internal static OcrPoint GetCenter(OcrBlock block)
    {
        var b = GetBounds(block);
        return new(b.XCenter, b.YCenter);
    }

    // Знаковый зазор: отрицательное значение означает перекрытие по X.
    internal static double HorizontalGap(OcrBounds left, OcrBounds right) => right.XMin - left.XMax;
    internal static double VerticalCenterDistance(OcrBounds a, OcrBounds b) => Math.Abs(a.YCenter - b.YCenter);

    // Длины сторон для будущего выпрямления области даты, не ширина bbox.
    internal static double GetDistance(OcrPoint a, OcrPoint b) => double.Hypot(a.X - b.X, a.Y - b.Y);

    // LINQ OrderBy сохраняет порядок равных ключей, как Python list.sort.
    internal static IReadOnlyList<OcrBlock> SortByY(IEnumerable<OcrBlock> blocks) =>
        blocks.OrderBy(b => GetBounds(b).YCenter).ToArray();
    internal static IReadOnlyList<OcrBlock> SortByX(IEnumerable<OcrBlock> blocks) =>
        blocks.OrderBy(b => GetBounds(b).XMin).ToArray();
}
