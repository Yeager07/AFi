using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Специализированные товарные форматы с явным НДС.</summary>
internal static class InlineTaxProductParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string p)=>new(p.Replace(@"\s",Space),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static Match Full(string s,string p,bool ignoreCase=false)=>ReceiptClassifier.Full(s,p,ignoreCase);
    private static bool Search(string s,string p)=>ReceiptClassifier.Search(s,p);
    private static decimal Money(string s)=>PythonNumeric.ParseDecimal(s);
    private static string[] Lines(IReadOnlyList<OcrRow> rows)=>rows.Select(ReceiptClassifier.RowText).ToArray();
    private static readonly (string Old,string New)[] Names=[("СЭНДВИЧ ЯПОНСКИЙ PHСOBЫ","СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ"),("СЭНДВИЧ ЯПОНСКИЙ PHCOBb","СЭНДВИЧ ЯПОНСКИЙ РИСОВЫ"),("ЛАПИА","ЛАПША"),("ЛΑПША","ЛАПША"),("ХАЧАПУРИ CbPOM","ХАЧАПУРИ С СЫРОМ"),("БЕРН СОЧНАЯ ЗНЕРГИЯ","БЕРН СОЧНАЯ ЭНЕРГИЯ"),("Колбаски Дым4ики","Колбаски Дымчики")];
    internal static string FixTaxName(string name)
    {
        foreach(var (old,replacement) in Names)name=Rx(@"(?<!\w)"+Regex.Escape(old)+@"(?!\w)").Replace(name,replacement);
        return name;
    }
    private static Match Payment(string s)=>Full(s,@"БЕЗНАЛИЧНЫМИ\s*[:=\-]?\s*(\d+\.\d{2})");
    private static (int End,decimal Expected)? TaxFormatBounds(IReadOnlyList<OcrRow> rows,string label)
    {
        var lines=Lines(rows).Select(TextNormalizer.NormalizeHeader).ToArray();
        var ends=lines.Select((s,i)=>(Index:i,Match:Full(s,label+@"\s*[:=\-]?\s*(\d+\.\d{2})"))).Where(x=>x.Match.Success).ToArray();
        if(ends.Length!=1||!lines.Any(s=>s.Contains("ККТ",StringComparison.Ordinal)))return null;
        int end=ends[0].Index;decimal expected=Money(ends[0].Match.Groups[1].Value);
        var payments=lines[(end+1)..].Select(Payment).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
        bool approved=false;
        if(label.StartsWith("ИТОГО",StringComparison.Ordinal)&&payments.Length==1&&payments[0]!=expected)
        {
            var bank=Enumerable.Range(0,end).Where(i=>lines[i]=="БАНКОВСКИЕ ОПЛАТЫ").ToArray();
            if(bank.Length==1)
            {
                var slip=lines[(bank[0]+1)..end];
                var amounts=slip.Select(s=>Full(s,@"СУММА\(РУБ\)\s*:\s*(\d+\.\d{2})")).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
                string a=payments[0].ToString("F2",CultureInfo.InvariantCulture),b=expected.ToString("F2",CultureInfo.InvariantCulture);
                approved=amounts.Length==1&&amounts[0]==expected&&slip.Count(s=>s=="ОДОБРЕНО")==1&&slip.Any(s=>s.StartsWith("ТЕРМИНАЛ:",StringComparison.Ordinal))&&a.Length==b.Length&&a.Zip(b).Count(x=>x.First!=x.Second)==1;
            }
        }
        if(expected<=0||((payments.Length!=1||payments[0]!=expected)&&!approved)||lines.Any(s=>Search(s,@"(?<!БЕЗ)\bНАЛИЧНЫМИ\b|ВОЗВРАТ|ОТКАЗ|ОТМЕНА|НЕ ОДОБРЕНО|ОТКЛОНЕНО")))return null;
        return (end,expected);
    }
    private static ReceiptItem? TaxItem(string name,decimal qty,decimal price,decimal amount,Dictionary<string,JsonElement>? extra=null)
    {
        name=TextNormalizer.CleanEdges(name);
        if(Regex.Matches(name,@"[А-Яа-яЁё]").Count<3||ProductRowParser.ShouldSkipRow(TextNormalizer.NormalizeHeader(name)))return null;
        return new ReceiptItem{Name=FixTaxName(ReceiptNameCorrector.FixName(name)),NameRaw=name,Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(amount),AdditionalFields=extra};
    }
    private static JsonElement Raw(decimal value)=>JsonSerializer.SerializeToElement(PythonNumeric.FloatFromDecimal(value));
    private static decimal Sum(IEnumerable<ReceiptItem> items)=>PythonNumeric.SumDecimal(items.Select(i=>PythonNumeric.DecimalFromFloat(i.Total)));
    internal static bool ConfirmInlineTax(IReadOnlyList<OcrRow> rows)=>ParseInlineTaxProducts(rows).Count>0;
    internal static IReadOnlyList<ReceiptItem> ParseInlineTaxProducts(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return InlineCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> InlineCore(IReadOnlyList<OcrRow> rows)
    {
        var bounds=TaxFormatBounds(rows,@"ИТОГО (?:К )?ОПЛАТЕ");if(bounds is null)return [];
        var (end,expected)=bounds.Value;var lines=Lines(rows);
        var arrivals=Enumerable.Range(0,end).Where(i=>Search(TextNormalizer.NormalizeHeader(lines[i]),@"<ПРИХОД\s*$")).ToArray();
        if(arrivals.Length!=1)return [];
        var items=new List<ReceiptItem>();
        foreach(string line in lines[(arrivals[0]+1)..end])
        {
            if(TextNormalizer.NormalizeHeader(line)=="БАНКОВСКИЕ ОПЛАТЫ")break;
            var m=Full(line,@"(?:(?:Ш[ТT]|[WI][ТT])\.?(?:\[[МM][+][J\]]\d{4})?\s*)?(?<name>.+?)\s+(?:НДС|[HН][AАΔД][CС])\s*:\s*(?:10|22|20|0)%\s+(?<price>\d+\.\d{2})\s+(?:(?<qty>\d+)\s+)?(?<amount>\d+\.\d{2})",true);
            if(!m.Success)return [];
            decimal price=Money(m.Groups["price"].Value),amount=Money(m.Groups["amount"].Value);
            if(price<=0||amount<=0)return [];
            decimal qty=m.Groups["qty"].Success?Money(m.Groups["qty"].Value):amount/price;
            if(qty<=0||qty!=decimal.Truncate(qty)||qty*price!=amount)return [];
            var item=TaxItem(m.Groups["name"].Value,qty,price,amount);if(item is null)return [];
            items.Add(item);
        }
        if(items.Count==0||Sum(items)!=expected||!lines[(arrivals[0]+1)..end].Any(s=>Rx(@"^(?:Ш[ТT]|[WI][ТT])(?:\.|\s)").IsMatch(s)))return [];
        foreach(string line in lines[(end+1)..])
        {
            var m=Payment(TextNormalizer.NormalizeHeader(line));
            if(m.Success&&Money(m.Groups[1].Value)!=expected)
            {
                var old=items[0];items[0]=new ReceiptItem{Name=old.Name,NameRaw=old.NameRaw,Quantity=old.Quantity,Price=old.Price,Total=old.Total,AdditionalFields=new(){["payment_raw"]=Raw(Money(m.Groups[1].Value))}};
            }
        }
        return items;
    }
    internal static IReadOnlyList<ReceiptItem> ParseTaxPriceFirstProducts(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return TaxPriceCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> TaxPriceCore(IReadOnlyList<OcrRow> rows)
    {
        var bounds=TaxFormatBounds(rows,"ИТОГ");if(bounds is null)return [];
        var (end,expected)=bounds.Value;var lines=Lines(rows);
        if(!lines.Any(s=>Full(TextNormalizer.NormalizeHeader(s),@"(?:КАССОВЫЙ|КОССВВЫЙ) ЧЕК").Success))return [];
        var items=new List<ReceiptItem>();bool started=false;
        foreach(string line in lines[..end])
        {
            if(!Search(TextNormalizer.NormalizeHeader(line),@"^(?:НДС|НАС|NDС)\s+\d")){if(started)return [];continue;}
            started=true;
            var m=Full(line,@"(?:НДС|[HН][AАД][CС]|ND[CС])\s+(?:10|22|20|0)%?\s+\d{4,8}\s+(?<name>.+?)\s+(?<price>\d+\.\d{2})(?<calc>(?:[*-].+|\d+\.-\d+\.\d{2}))",true);
            if(!m.Success)return [];
            decimal price=Money(m.Groups["price"].Value),priceRaw=price,qty,raw;
            string calc=m.Groups["calc"].Value;
            var explicitQty=Full(calc,@"\*(\d+)(?:Ш[ТT]|W[ТT]|[ТT])\.?[=-](\d+\.\d{2})",true);
            var damaged=Full(calc,@"-(\d+)\.-(\d+\.\d{2})");var fused=Full(calc,@"(\d+)\.-(\d+\.\d{2})");
            if(fused.Success)
            {
                raw=Money(fused.Groups[2].Value);var candidates=new List<(decimal Price,decimal Qty)>();
                for(int d=0;d<10;d++)for(int q=2;q<100;q++)
                {decimal p=decimal.Truncate(price*10)/10+d/100m;if(p*q==raw)candidates.Add((p,q));}
                string integer=decimal.Truncate(raw).ToString("F0",CultureInfo.InvariantCulture);
                if(candidates.Count!=1||integer[1..]!=fused.Groups[1].Value||price<=0)return [];
                (price,qty)=candidates[0];
            }
            else
            {
                if(price<=0||(!explicitQty.Success&&!damaged.Success))return [];
                raw=Money((explicitQty.Success?explicitQty:damaged).Groups[2].Value);
                qty=explicitQty.Success?Money(explicitQty.Groups[1].Value):raw/price;
                if(explicitQty.Success&&explicitQty.Groups[1].Value=="10"&&Full(calc,@"\*10[ТT]\.?[=-]\d+\.\d{2}",true).Success&&raw==price)qty=1;
            }
            if(qty<=0||qty!=decimal.Truncate(qty))return [];
            decimal amount=qty*price;
            if(damaged.Success&&(amount!=raw||decimal.Truncate(amount)!=Money(damaged.Groups[1].Value)))return [];
            if(Math.Abs(raw-amount)>.10m)return [];
            var extra=new Dictionary<string,JsonElement>();if(raw!=amount)extra["total_raw"]=Raw(raw);if(price!=priceRaw)extra["price_raw"]=Raw(priceRaw);
            var item=TaxItem(m.Groups["name"].Value,qty,price,amount,extra.Count==0?null:extra);if(item is null)return [];
            items.Add(item);
        }
        return items.Count>0&&Sum(items)==expected?items:[];
    }
}
