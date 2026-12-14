using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Перенос _validate_ocr_block из Python v3.12.8.1.1.</summary>
internal static class OcrBlockValidator
{
    private const double MaxCoordinate = 1_000_000_000d;

    internal static bool IsValid(OcrBlock? block)
    {
        if (block is null || IsBlank(block.Text) ||
            !double.IsFinite(block.Confidence) || block.Confidence < 0 || block.Confidence > 1)
            return false;

        var points = block.BoundingBox;
        if (points is null || points.Length != 4) return false;

        foreach (var point in points)
        {
            if (!IsValidCoordinate(point.X) || !IsValidCoordinate(point.Y))
                return false;
        }

        // ==================== Геометрия ====================
        // Порядок вершин сохраняется; принимаются оба направления обхода.
        int direction = 0;
        for (int i = 0; i < 4; i++)
        {
            int sign = TurnSign(points, block.IntegerCoordinateMask, i);
            if (sign == 0 || (direction != 0 && direction != sign))
                return false;
            direction = sign;
        }
        return true;
    }

    private static bool IsBlank(string? text)
    {
        if (string.IsNullOrEmpty(text)) return true;
        // Python str.strip(): дополнительно U+001C..U+001F.
        foreach (char c in text)
            if (!char.IsWhiteSpace(c) && c is not (>= '\u001c' and <= '\u001f'))
                return false;
        return true;
    }

    private static bool IsValidCoordinate(double value) =>
        double.IsFinite(value) && value >= 0 && value <= MaxCoordinate;

    private static bool IsInteger(double value, byte mask, int bit) =>
        (mask & (1 << bit)) != 0 && value == Math.Truncate(value);

    private static int TurnSign(OcrPoint[] p, byte mask, int i)
    {
        int j = (i + 1) % 4, k = (i + 2) % 4;
        var a = p[i]; var b = p[j]; var c = p[k];
        double dx1 = b.X - a.X, dy1 = b.Y - a.Y;
        double dx2 = c.X - b.X, dy2 = c.Y - b.Y;
        // int-int в Python остаётся int, даже если остальные координаты float.
        bool leftInteger = IsInteger(a.X, mask, 2 * i) && IsInteger(b.X, mask, 2 * j) &&
                           IsInteger(b.Y, mask, 2 * j + 1) && IsInteger(c.Y, mask, 2 * k + 1);
        bool rightInteger = IsInteger(a.Y, mask, 2 * i + 1) && IsInteger(b.Y, mask, 2 * j + 1) &&
                            IsInteger(b.X, mask, 2 * j) && IsInteger(c.X, mask, 2 * k);
        // |произведение| <= 1e18, |разность| <= 2e18: Int64 достаточно.
        long leftExact = leftInteger ? (long)dx1 * (long)dy2 : 0L;
        long rightExact = rightInteger ? (long)dy1 * (long)dx2 : 0L;
        if (leftInteger && rightInteger)
            return Math.Sign(leftExact - rightExact);
        double left = leftInteger ? (double)leftExact : dx1 * dy2;
        double right = rightInteger ? (double)rightExact : dy1 * dx2;
        return Math.Sign(left - right);
    }
}
