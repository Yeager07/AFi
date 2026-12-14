using System.Text.Json;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Читает отдельные блоки без отказа всего массива при повреждённой записи.</summary>
internal static class OcrBlockDecoder
{
    internal static IReadOnlyList<OcrBlock> Decode(JsonElement input)
    {
        var result = new List<OcrBlock>();
        if (input.ValueKind != JsonValueKind.Array) return result;
        foreach (var entry in input.EnumerateArray())
            if (TryDecode(entry, out var block)) result.Add(block!);
        return result;
    }

    internal static bool TryDecode(JsonElement entry, out OcrBlock? block)
    {
        block = null;
        if (entry.ValueKind != JsonValueKind.Object ||
            !entry.TryGetProperty("text", out var text) || text.ValueKind != JsonValueKind.String ||
            !entry.TryGetProperty("confidence", out var confidence) || !TryNumber(confidence, out var score) ||
            !entry.TryGetProperty("bbox", out var bbox) || bbox.ValueKind != JsonValueKind.Array || bbox.GetArrayLength() != 4)
            return false;

        var points = new OcrPoint[4];
        byte mask = 0;
        for (int i = 0; i < points.Length; i++)
        {
            var pair = bbox[i];
            if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2 ||
                !TryNumber(pair[0], out var x) || !TryNumber(pair[1], out var y))
                return false;
            points[i] = new OcrPoint(x, y);
            if (IsIntegerToken(pair[0])) mask |= (byte)(1 << (i * 2));
            if (IsIntegerToken(pair[1])) mask |= (byte)(1 << (i * 2 + 1));
        }

        string? value;
        try { value = text.GetString(); }
        catch (InvalidOperationException) { return false; }
        catch (JsonException) { return false; }
        if (value is null) return false;

        // Копируем только разрешённые внешние поля. Восстановительные признаки
        // из входного JSON не попадают в модель.
        var candidate = new OcrBlock
        {
            Text = value, Confidence = score, BoundingBox = points,
            IntegerCoordinateMask = mask
        };
        if (!OcrBlockValidator.IsValid(candidate)) return false;
        block = candidate;
        return true;
    }

    private static bool TryNumber(JsonElement value, out double number)
    {
        number = 0;
        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out number) && double.IsFinite(number);
    }

    private static bool IsIntegerToken(JsonElement value)
    {
        string raw = value.GetRawText();
        return !raw.Contains('.') && !raw.Contains('e') && !raw.Contains('E');
    }
}
