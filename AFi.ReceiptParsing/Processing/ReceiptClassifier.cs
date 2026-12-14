using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Контекстная классификация из стабильного Python-парсера.</summary>
internal static class ReceiptClassifier
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private const string TotalLabel = @"(?:ИТОГО?\s+(?:К\s+)?ОПЛАТЕ|ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)";
    private const RegexOptions Options = RegexOptions.CultureInvariant;

    internal static string Trim(string s)
    {
        int a=0, b=s.Length;
        while(a<b && PythonUnicode.IsSpace(s[a])) a++;
        while(b>a && PythonUnicode.IsSpace(s[b-1])) b--;
        return s[a..b];
    }

    // Python re \s включает U+001C..U+001F; в lookahead используем альтернативу, не вложенный класс.
    private static string Pattern(string p) => p.Replace(@"\s", Space);
    internal static bool Search(string s,string p) => Regex.IsMatch(s,Pattern(p),Options);
    internal static Match Full(string s,string p,bool ignoreCase=false) => Regex.Match(s,@"\A(?:"+Pattern(p)+@")\z",Options | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
    internal static string RowText(OcrRow row) => Trim(string.Join(" ",row.Blocks.Select(b=>b.Text)));
    private static string[] Lines(IReadOnlyList<OcrRow> rows) => rows.Select(r=>Trim(TextNormalizer.NormalizeHeader(RowText(r)))).ToArray();

    internal static bool IsAuxiliaryTotal(string text) => Search(TextNormalizer.NormalizeHeader(text),"^"+TotalLabel+@"[ :.=]+(?:КОМИССИ|БОНУС|БАЛЛ|СКИД)");
    private static bool HasTerminal(IEnumerable<string> lines) => lines.Any(s=>Search(s,@"^ТЕРМИНАЛ\s*[:№]"));
    private static bool HasPayment(IEnumerable<string> lines) => lines.Any(s=>Full(s,@"ОПЛАТА\s*[:.]?").Success);
    internal static bool IsTerminalReceipt(IReadOnlyList<OcrRow> rows)
    {
        var lines=rows.Select(r=>TextNormalizer.NormalizeHeader(RowText(r))).ToArray();
        if(lines.Any(s=>Search(s,@"\b(?:ОТКАЗ|ОТКЛОНЕНО|ОТМЕНА|ВОЗВРАТ|НЕ ОДОБРЕНО)\b"))) return false;
        return HasTerminal(lines)&&HasPayment(lines)&&lines.Any(s=>Full(s,@"ОДОБРЕНО\s*[:.!]?").Success);
    }

    internal static ReceiptType Classify(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var lines=Lines(rows);
        int headerEnd=Array.FindIndex(lines,TotalMarkerRecovery.IsProductZoneHeader);
        if(headerEnd<0) headerEnd=lines.Length;
        var head=lines.Take(Math.Min(headerEnd,10)).ToArray();
        bool fiscal=lines.Any(s=>Search(s,@"КАССОВ(?:ЫЙ|ИЙ|ИI) ЧЕК\b"));
        bool productHeader=lines.Any(TotalMarkerRecovery.IsProductZoneHeader);
        bool total=lines.Any(s=>Search(s,@"^(?:ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)(?=\s|[:.,=\d]|$)")&&!IsAuxiliaryTotal(s));

        // Приоритеты сохранены в исходном порядке: специализированные документы,
        // подтверждённая розница, переводы, многострочные билеты, терминал.
        if(head.Any(s=>Search(s,@"^БЛАНК-[З3]АКАЗ(?:\s|$)"))) return ReceiptType.Form;
        if(head.Contains("БИЛЕТ НА АВТОБУС")&&(fiscal||lines.Any(s=>s.StartsWith("СТОИМОСТЬ ПО ТАРИФУ",StringComparison.Ordinal)))) return ReceiptType.Tickets;
        if(lines.Any(s=>Search(s,@"^\d+\.\s*БИЛЕТ НА КОНЦЕРТ\b"))&&fiscal&&lines.Contains("АГЕНТ")) return ReceiptType.Tickets;
        if(head.Any(s=>Search(s,@"\bАПТЕЧН[ЫИЙ]+\s+ПУНКТ\b|^АПТЕКА(?:\s|$)|^МЕСТО РАСЧЕТОВ\s+АПТЕКА\b"))&&(fiscal||productHeader||total)) return ReceiptType.Pharmacy;
        if(head.Any(s=>Search(s,@"\bБУРГЕР\s+(?:РУС|КИНГ)\b|\bBURGERKING\b|\bBURGER\s+KING\b|^МАКДОНАЛДС(?:\s|$)|^KFC(?:\s|$)"))&&(total||fiscal||productHeader)) return ReceiptType.Fastfood;
        if(productHeader||(fiscal&&total))
        {
            if(!productHeader&&MultilineTicketParser.Parse(rows).Count>0) return ReceiptType.Tickets;
            return ReceiptType.Products;
        }
        if(lines.Any(s=>Full(s,@"СУММА\s+ПЕРЕВОДА\s*[:=]?\s*(.*)").Success)||(lines.Contains("ЧЕК ПО ОПЕРАЦИИ")&&lines.Contains("ПЕРЕВОД ПО СБП"))) return ReceiptType.Transfer;
        if(MultilineTicketParser.Parse(rows).Count>0) return ReceiptType.Tickets;
        // Как в Python: неполный терминальный чек направляется строгому
        // обработчику, а не превращается в обычный товарный fallback.
        if(IsTerminalReceipt(rows)||(HasTerminal(lines)&&HasPayment(lines))) return ReceiptType.Terminal;
        return total?ReceiptType.Products:ReceiptType.Unknown;
    }
}
