using System.Text.Json;

namespace AFi.ReceiptParsing.Tests;

// .NET 10 DeepEquals: порядок объектов незначим, массивы упорядочены;
// JSON-числа сравниваются по точному значению, без допуска.
internal static class JsonParity
{
    public static bool EqualsJson(string expected, string actual)
    {
        using var left = JsonDocument.Parse(expected);
        using var right = JsonDocument.Parse(actual);
        return JsonElement.DeepEquals(left.RootElement, right.RootElement);
    }
}
