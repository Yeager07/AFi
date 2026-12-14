using System.Text;
using System.Text.RegularExpressions;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Четыре базовые функции нормализации из стабильного Python-парсера.</summary>
internal static class TextNormalizer
{
    // Python re \s и str.strip() включают U+001C..U+001F.
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static readonly Regex Spaces = new(Space + "+", RegexOptions.CultureInvariant);
    private static readonly Regex TrailingX = new(Space + @"+[XxХх]$", RegexOptions.CultureInvariant);
    private static readonly char[] EdgeCharacters = ['*', '.', ',', ';', ':', ' ', '\t'];

    // ==================== Заголовки ====================

    internal static string NormalizeHeader(string text)
    {
        var upper = PythonUnicode.Upper(text);
        var result = new StringBuilder(upper.Length);
        foreach (char c in upper)
            result.Append(c switch
            {
                'A' => 'А', 'B' => 'В', 'C' => 'С', 'E' => 'Е',
                'H' => 'Н', 'K' => 'К', 'M' => 'М', 'O' => 'О',
                'P' => 'Р', 'T' => 'Т', 'X' => 'Х', 'Y' => 'У', _ => c
            });
        return result.ToString();
    }

    // ==================== НДС ====================

    internal static string NormalizeVat(string text)
    {
        // В Python первая замена: [НH][АA][СCсc]\s*(?=\d).
        var points = PythonUnicode.CodePoints(text);
        var first = new StringBuilder(text.Length);
        for (int i = 0; i < points.Length;)
        {
            if (i + 2 < points.Length && points[i] is ('Н' or 'H') &&
                points[i + 1] is ('А' or 'A') && points[i + 2] is ('С' or 'C' or 'с' or 'c'))
            {
                int next = i + 3;
                while (next < points.Length && PythonUnicode.IsSpace(points[next])) next++;
                if (next < points.Length && PythonUnicode.IsDigit(points[next]))
                {
                    first.Append("НДС ");
                    i = next;
                    continue;
                }
            }
            PythonUnicode.Append(first, points[i++]);
        }

        // Вторая замена: НД[СCcс5](?=\d). Регистр не игнорируется.
        points = PythonUnicode.CodePoints(first.ToString());
        var second = new StringBuilder(first.Length);
        for (int i = 0; i < points.Length;)
        {
            if (i + 3 < points.Length && points[i] == 'Н' && points[i + 1] == 'Д' &&
                points[i + 2] is ('С' or 'C' or 'c' or 'с' or '5') && PythonUnicode.IsDigit(points[i + 3]))
            {
                second.Append("НДС");
                i += 3;
                continue;
            }
            PythonUnicode.Append(second, points[i++]);
        }
        return Spaces.Replace(second.ToString(), " ");
    }

    // ==================== OCR-символы рядом с числами ====================

    internal static string NormalizeOcr(string text)
    {
        var input = PythonUnicode.CodePoints(text);
        var first = (int[])input.Clone();
        for (int i = 1; i + 1 < input.Length; i++)
            if (input[i] is ('О' or 'O' or 'o') && PythonUnicode.IsDigit(input[i - 1]) &&
                PythonUnicode.IsDigit(input[i + 1]))
                first[i] = '0';

        // Второй re.sub видит результат первого, но не собственные замены.
        var second = (int[])first.Clone();
        for (int i = 1; i + 1 < first.Length; i++)
        {
            if (first[i] is not ('О' or 'O' or 'o') || !PythonUnicode.IsDigit(first[i - 1])) continue;
            int next = i + 1;
            while (next < first.Length && PythonUnicode.IsDigit(first[next])) next++;
            if (next < first.Length && first[next] is ('Г' or 'г' or 'К' or 'к' or 'М' or 'м' or 'Л' or 'л'))
                second[i] = '0';
        }
        var result = new StringBuilder(text.Length);
        foreach (int point in second) PythonUnicode.Append(result, point);
        return NormalizeVat(result.ToString());
    }

    // ==================== Очистка краёв ====================

    internal static string CleanEdges(string text)
    {
        text = text.Trim(EdgeCharacters);
        // $ допускает позицию перед завершающим LF, как Python re.
        text = TrailingX.Replace(text, "");
        int start = 0, end = text.Length;
        while (start < end && PythonUnicode.IsSpace(text[start])) start++;
        while (end > start && PythonUnicode.IsSpace(text[end - 1])) end--;
        return Spaces.Replace(text[start..end], " ");
    }
}
