using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Альтернативный формат: цена * количество = стоимость.</summary>
internal static class PriceFirstProductParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string p) => new(p.Replace(@"\s",Space),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Product=Rx(@"\A(?<name>.+?)\s+(?<price>\d+[.,]\d{2})\s*\*\s*(?<qty>\d+)\s*(?:Ш[ТT]|[WM][ТTR])\.?\s*[=-]\s*(?<amount>\d+[., ]\d{2})\s*\z");
    private static Match Full(string s,string p)=>ReceiptClassifier.Full(s,p);
    private static bool Search(string s,string p)=>ReceiptClassifier.Search(s,p);
    private static decimal Money(string s)=>PythonNumeric.ParseDecimal(s.Replace(',','.').Replace(' ','.'));
    internal static string FixPriceFirstName(string name)
    {
        name=Rx(@"^Вола(?=\s+минеральная\b)").Replace(name,"Вода");
        name=Rx(@"^(?:Сам-\s*болы|Сши\s+болы)(?=\s+с курицей и соусом Никей\b)").Replace(name,"Суши-болы");
        name=Rx(@"^(Капучино Миндальное\. Миндаль)\s*>$").Replace(name,"$1");
        return ReceiptNameCorrector.FixName(name);
    }

    // expected используется только для проверки дефиса-разделителя без рекурсии FindTotal.
    internal static IReadOnlyList<ReceiptItem> ParsePriceFirstProducts(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax,decimal? expected=null)
    {
        ArgumentNullException.ThrowIfNull(rows);ArgumentNullException.ThrowIfNull(confirmInlineTax);
        try{return ParseCore(rows,confirmInlineTax,expected);}
        catch(OverflowException){return [];}
        catch(FormatException){return [];}
    }
    internal static bool ConfirmPriceFirst(IReadOnlyList<OcrRow> rows,decimal expected,
        Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax)=>ParsePriceFirstProducts(rows,confirmInlineTax,expected).Count>0;

    private static IReadOnlyList<ReceiptItem> ParseCore(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax,decimal? expected)
    {
        var lines=rows.Select(ReceiptClassifier.RowText).ToArray();
        var upper=lines.Select(TextNormalizer.NormalizeHeader).ToArray();
        bool fiscal=upper.Any(s=>s.Contains("ККТ",StringComparison.Ordinal))&&upper.Any(s=>Search(s,@"^МНН\s*\d{10,12}$"));
        bool arrival=upper.Any(s=>ReceiptClassifier.Trim(s)=="ПРИХОД");
        if(!arrival&&fiscal&&upper.Contains("ОНЛАЙН-КАССА"))arrival=upper.Contains("ГРИХОД");
        if(!arrival||!upper.Any(s=>s.Contains("КАССОВЫЙ",StringComparison.Ordinal)))return [];
        int end=Array.FindIndex(upper,s=>Search(s,@"^ИТОГ\s*[:.]?\s*[-=]?\s*\d+[.,]\d{2}$"));
        if(end<0)return [];
        if(expected is null)
        {
            var total=ReceiptTotalResolver.FindTotal(rows,(r,e)=>ConfirmPriceFirst(r,e,confirmInlineTax),confirmInlineTax).Amount;
            if(total is null)return [];
            expected=PythonNumeric.DecimalFromFloat(total.Value);
        }
        else
        {
            var markers=upper.Select(s=>Full(s,@"ИТОГ\s*[:.]?\s*-\s*(\d+[.,]\d{2})")).Where(m=>m.Success).ToArray();
            if(markers.Length!=1||Money(markers[0].Groups[1].Value)!=expected.Value)return [];
        }
        var tail=upper[(end+1)..];
        if(tail.Any(s=>Search(s,@"^(?:ОПЛАТА\s*:\s*)?НАЛИЧН")||Search(s,@"ВОЗВРАТ|ОТКАЗ|ОТМЕНА|НЕ ОДОБРЕНО")))return [];
        var payments=tail.Select(s=>Full(s,@"БЕЗНАЛИЧНЫМИ\s*[:=\-]?\s*(\d+[.,]\d{2})")).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
        if(payments.Length!=1||payments[0]!=expected.Value)
        {
            if(payments.Length>0||!fiscal||!upper.Contains("ОНЛАЙН-КАССА")||tail.Any(s=>Search(s,@"БЕЗНАЛ|НАЛИЧН|СДАЧА|ОТКАЗ|ОТМЕН|ВОЗВРАТ")))return [];
            var bank=Enumerable.Range(0,tail.Length).Where(i=>Full(tail[i],@"ПАО\s+СБЕРБАНК").Success).ToArray();
            var approved=Enumerable.Range(0,tail.Length).Where(i=>tail[i]=="ОДОБРЕНО").ToArray();
            var net=tail.Select((s,i)=>(Index:i,Match:Full(s,@"СУММА\s+[Б6]Е[З3]\s+НДС\s*[:=\-]?\s*(\d+[.,]\d{2})"))).Where(x=>x.Match.Success).ToArray();
            if(bank.Length!=1||approved.Length!=1||net.Length!=1)return [];
            int n=net[0].Index;
            if(!(bank[0]<approved[0]&&approved[0]<n)||Money(net[0].Match.Groups[1].Value)!=expected.Value||n+1>=tail.Length)return [];
            var bankAmounts=tail[(bank[0]+1)..approved[0]].Select(s=>Full(s,@"СУММА\s*[<«]\s*РУБ[»>]\s*:\s*(\d+[.,]\d{2})")).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
            var unlabeled=Full(tail[n+1],@"[=\-]\s*(\d+[.,]\d{2})");
            if(bankAmounts.Length!=1||bankAmounts[0]!=expected.Value||!unlabeled.Success||Money(unlabeled.Groups[1].Value)!=expected.Value)return [];
        }
        var items=new List<ReceiptItem>();decimal calculated=0;
        for(int i=0;i<end;i++)
        {
            var m=Product.Match(lines[i]);
            if(!m.Success){if(Search(lines[i],@"\d+[.,]\d{2}\s*\*"))return [];continue;}
            if(i+1>=end||!Search(upper[i+1],@"^(?:НДС|НАС)\s+НЕ\s+ОБЛАГАЕТСЯ\b"))return [];
            string name=TextNormalizer.CleanEdges(m.Groups["name"].Value);
            if(Regex.Matches(name,@"[А-Яа-яЁё]").Count<3||ProductRowParser.ShouldSkipRow(TextNormalizer.NormalizeHeader(name)))return [];
            decimal price=Money(m.Groups["price"].Value),qty=Money(m.Groups["qty"].Value),raw=Money(m.Groups["amount"].Value);
            if(qty<=0||price<=0)return [];
            decimal amount=price*qty;
            Dictionary<string,JsonElement>? extra=null;
            if(raw!=amount)extra=new(){["total_raw"]=JsonSerializer.SerializeToElement(PythonNumeric.FloatFromDecimal(raw))};
            items.Add(new ReceiptItem{Name=FixPriceFirstName(name),NameRaw=name,Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(amount),AdditionalFields=extra});
            calculated+=amount;
        }
        return items.Count>0&&calculated==expected.Value?items:[];
    }
}
