using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Геометрическая часть Python-функции _crop.</summary>
internal static class DateCropGeometry
{
    internal static DateCropPlan Calculate(int imageWidth, int imageHeight,
        int ocrWidth, int ocrHeight, IReadOnlyList<OcrPoint> bbox)
    {
        ArgumentNullException.ThrowIfNull(bbox);
        if (imageWidth <= 0 || imageHeight <= 0 || ocrWidth <= 0 || ocrHeight <= 0 || bbox.Count != 4)
            throw new ArgumentException("Invalid crop geometry.");

        var points = bbox.Select(p => new OcrPoint(
            p.X * imageWidth / ocrWidth, p.Y * imageHeight / ocrHeight)).ToArray();
        if (points.Any(p => !double.IsFinite(p.X) || !double.IsFinite(p.Y) ||
            p.X < 0 || p.X > imageWidth || p.Y < 0 || p.Y > imageHeight))
            throw new ArgumentException("Crop outside image.");

        var a = points[0]; var b = points[1]; var c = points[2]; var d = points[3];
        double width = Math.Max(OcrGeometry.GetDistance(a, b), OcrGeometry.GetDistance(d, c));
        double height = Math.Max(OcrGeometry.GetDistance(a, d), OcrGeometry.GetDistance(b, c));
        if (width < 10 || height < 5 || width / height < 2 || width / height > 30)
            throw new ArgumentException("Unexpected date crop size.");

        double scale = Math.Min(3, Math.Min(Math.Max(1, 96 / height), 1800 / width));
        int scaledWidth = Math.Max(1, (int)PythonNumeric.RoundFloat(width * scale, 0));
        int scaledHeight = Math.Max(1, (int)PythonNumeric.RoundFloat(height * scale, 0));
        // PIL QUAD: верхняя левая, нижняя левая, нижняя правая, верхняя правая.
        return new DateCropPlan(Array.AsReadOnly(new[] { a, d, c, b }), scaledWidth, scaledHeight, 12);
    }
}
