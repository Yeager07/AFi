using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Строгие форматы одиночной покупки и аванса.</summary>
internal static class SinglePurchaseParser
{
    private static Match Full(string s,string p)=>ReceiptClassifier.Full(s,p);
    private static bool Search(string s,string p)=>ReceiptClassifier.Search(s,p);
    private static decimal Money(string s)=>PythonNumeric.ParseDecimal(s);
    private static bool ConfirmPrice(IReadOnlyList<OcrRow> rows,decimal expected)=>PriceFirstProductParser.ConfirmPriceFirst(rows,expected,InlineTaxProductParser.ConfirmInlineTax);
    private static (string[] Lines,int End,decimal Expected)? SinglePurchaseBounds(IReadOnlyList<OcrRow> rows)
    {
        var lines=rows.Select(r=>ReceiptClassifier.Trim(TextNormalizer.NormalizeHeader(ReceiptClassifier.RowText(r)))).ToArray();
        if(!lines.Any(s=>Full(s,@"КАССОВ(?:ЫЙ|ИЙ)(?: ЧЕК)?").Success)||!lines.Contains("ПРИХОД")||!lines.Any(s=>Search(s,@"\bРН ККТ\b"))||!lines.Any(s=>Search(s,@"\b[З3]Н ККТ\b"))||lines.Any(s=>Search(s,@"ВОЗВРАТ|ОТМЕНА|ОТКАЗ|НЕ ОДОБРЕНО")))return null;
        var ends=lines.Select((s,i)=>(Index:i,Match:Full(s,@"ИТОГ(?:О)?\s*[:=≡]?\s*(\d+(?:\.\d{2})?)"))).Where(x=>x.Match.Success).ToArray();
        if(ends.Length!=1)return null;
        int end=ends[0].Index;decimal expected=Money(ends[0].Match.Groups[1].Value);
        var tail=lines[(end+1)..];
        var payments=tail.Select(s=>Full(s,@"(?:НАЛИЧНЫМИ|БЕ[З3]НАЛИЧН[ЫВ]МИ)\s*[:=≡]?\s*(\d+(?:\.\d{2})?)")).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
        if(expected<=0||payments.Length!=1||payments[0]!=expected||tail.Count(s=>Search(s,@"^(?:НАЛИЧН|БЕ[З3]НАЛИЧН|СДАЧА)"))!=1||ReceiptTotalResolver.FindTotal(rows,ConfirmPrice,InlineTaxProductParser.ConfirmInlineTax).Amount!=PythonNumeric.FloatFromDecimal(expected))return null;
        return (lines,end,expected);
    }
    internal static IReadOnlyList<ReceiptItem> ParseMultilinePurchase(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return MultilineCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> MultilineCore(IReadOnlyList<OcrRow> rows)
    {
        var bounds=SinglePurchaseBounds(rows);if(bounds is null)return [];
        var (lines,end,expected)=bounds.Value;
        var headers=Enumerable.Range(0,end).Where(i=>lines[i]=="КАССОВЫЙ ЧЕК").ToArray();if(headers.Length!=1)return [];
        int start=headers[0];var zone=lines[(start+1)..end];
        if(zone.Length is not (3 or 4)||!Full(zone[0],@"ПРОДАЖА\s+[№N]\s*\d+\s+СМЕНА\s+(?:А\s+)?[№N]\s*\d+").Success)return [];
        if(zone.Length==4&&!Full(zone[3],@"(?:НДС|НАС)\s*\d{1,2}%\s*[=≡]?\s*\d+\.\d{2}").Success)return [];
        var m=Full(zone[2],@"(\d+\.\d{3})\s*(?:ШТ|Т|WТ)\.?\s*Х\s*(\d+\.\d{2})\s*[=≡]\s*(\d+\.\d{2})");
        // Не помещаем расширяемый \\s внутрь класса символов.
        if(!m.Success||!Full(zone[1],@"[А-ЯЁ](?:[А-ЯЁA-Z-]|\s){2,100}").Success||Search(zone[1],@"НДС|НАС|АВАНС|ОПЛАТ|СУММА|КАСС|ИТОГ|БАНК|ПРИХОД|СМЕНА|ПРОДАЖА|ЧЕК"))return [];
        decimal qty=Money(m.Groups[1].Value),price=Money(m.Groups[2].Value),amount=Money(m.Groups[3].Value);
        if(qty<=0||qty!=decimal.Truncate(qty)||price<=0||qty*price!=amount||amount!=expected)return [];
        string name=TextNormalizer.CleanEdges(string.Join(" ",rows[start+2].Blocks.Select(b=>b.Text)));
        if(Regex.Matches(name,@"[А-Яа-яЁё]").Count<3||ProductRowParser.ShouldSkipRow(TextNormalizer.NormalizeHeader(name)))return [];
        string? raw=rows[start+2].Blocks[0].PurchaseNameRaw;
        return [new ReceiptItem{Name=ReceiptNameCorrector.FixName(name),NameRaw=string.IsNullOrEmpty(raw)?name:raw,Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(amount)}];
    }
    internal static IReadOnlyList<ReceiptItem> ParseAdvancePayment(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return AdvanceCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> AdvanceCore(IReadOnlyList<OcrRow> rows)
    {
        var bounds=SinglePurchaseBounds(rows);if(bounds is null)return [];
        var (lines,end,expected)=bounds.Value;
        var headers=Enumerable.Range(0,end).Where(i=>lines[i] is "КАССОВЫЙ" or "КАССОВЫЙ ЧЕК").ToArray();
        if(headers.Length!=1||end<3||lines[end-1]!="АВАНС"||lines.Count(s=>s=="АВАНС")!=1)return [];
        if(!Full(lines[end-2],@"(?:НДС|НАС) НЕ ОБЛАГАЕТСЯ").Success)return [];
        // Python slice is empty when start exceeds end.
        var prefix=lines.Skip(headers[0]+1).Take(Math.Max(0,end-3-(headers[0]+1))).ToArray();
        if(prefix.Length>0&&(prefix.Length!=1||!Full(prefix[0],@"(?:РАСЧЕТОВ|МЕСТО(?: РАСЧЕТОВ)?) [А-ЯЁ][А-ЯЁ -]{2,60}").Success))return [];
        var m=Full(lines[end-3],@"(\d+\.\d{2})\s*\*\s*1\s*[=≡]\s*(\d+\.\d{2})");
        if(!m.Success||Money(m.Groups[1].Value)!=expected||Money(m.Groups[2].Value)!=expected)return [];
        return [new ReceiptItem{Name="Аванс",NameRaw=string.Join(" ",rows[end-1].Blocks.Select(b=>b.Text)),Quantity=1,Price=PythonNumeric.FloatFromDecimal(expected),Total=PythonNumeric.FloatFromDecimal(expected)}];
    }
}
