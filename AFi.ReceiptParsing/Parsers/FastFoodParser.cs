using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Электронные заказы и кассовые чеки быстрого питания. До общей финансовой проверки (9.9).</summary>
internal static class FastFoodParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string p, bool ignoreCase = false) => new(p.Replace(@"\s", Space), RegexOptions.CultureInvariant | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
    private static Match Full(string s, string p, bool ignoreCase = false) => ReceiptClassifier.Full(s,p,ignoreCase);
    private static bool Search(string s,string p) => ReceiptClassifier.Search(s,p);
    private static string Trim(string s) => ReceiptClassifier.Trim(s);
    private static decimal Money(string s) => PythonNumeric.ParseDecimal(s.Replace(',','.'));
    private static string[] Lines(IReadOnlyList<OcrRow> rows) => rows.Select(ReceiptClassifier.RowText).ToArray();
    private static bool Rejected(IEnumerable<string> lines) => lines.Any(s=>Search(s,@"ВОЗВРАТ|ОТМЕНА|ОТКАЗ"));
    private static bool PaymentLabel(string s) => s.StartsWith("НАЛИЧН",StringComparison.Ordinal)||s.StartsWith("БЕЗНАЛИЧН",StringComparison.Ordinal);
    private static OcrBounds Geometry(OcrBlock b) => OcrGeometry.GetBounds(b) with { YCenter = PythonNumeric.SumCompensated(b.BoundingBox.Select(p=>p.Y))/4 };
    private static decimal Sum(IEnumerable<ReceiptItem> items) => PythonNumeric.SumDecimal(items.Select(i=>PythonNumeric.DecimalFromFloat(i.Total)));
    private static ReceiptItem Item(string raw,decimal qty,decimal price,decimal total,Dictionary<string,JsonElement>? extra=null) => new()
    {Name=FastFoodName(raw),NameRaw=raw,Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(total),AdditionalFields=extra};

    internal static string FastFoodName(string raw)
    {
        var name=raw;
        foreach(var (pattern,replacement) in new (string,string)[]{
            (@"\bBonnep\b","Воппер"),(@"\bC сыром\b","с сыром"),(@"\bBушня\b","Вишня"),
            (@"\bHaггетсb\b","Наггетсы"),(@"\(6W[TТ]\.\)","(6 шт.)"),(@"\b6ут\.","бут."),
            (@"\b6/с\b","б/с"),(@"(?<=\s)о,5","0,5"),(@"\b(Воппер)\s+р\s+(с сыром)\b","$1 $2")})
            name=Rx(pattern,true).Replace(name,replacement);
        return ReceiptNameCorrector.FixName(name);
    }

    // Сумма и метка оплаты должны быть единственными соседними блоками.
    internal static bool FastFoodSplitPayment(IReadOnlyList<OcrRow> rows,int end,decimal expected)
    {
        if(end<0||end>=rows.Count-2||rows[end+1].Blocks.Count!=1||rows[end+2].Blocks.Count!=1)return false;
        var a=rows[end+1].Blocks[0];var b=rows[end+2].Blocks[0];
        if(TextNormalizer.NormalizeHeader(b.Text)!="БЕЗНАЛИЧНЫМИ"||!Full(a.Text,@"\d+[.,]\d{2}").Success||a.BoundingBox is not {Length:4}||b.BoundingBox is not {Length:4})return false;
        var ga=Geometry(a);var gb=Geometry(b);
        return ga.XMin>gb.XMax&&Math.Abs(ga.YCenter-gb.YCenter)<=.55*Math.Max(ga.Height,gb.Height)&&Money(a.Text)==expected;
    }

    internal static IReadOnlyList<ReceiptItem> ParseFastFoodCandidates(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if(ReceiptClassifier.Classify(rows)!=ReceiptType.Fastfood||ReceiptPaymentAnalyzer.HasRejectedOperation(rows,ReceiptType.Fastfood))return [];
        var items=ProductParsingPipeline.ParseTable(rows);if(items.Count>0)return items;
        items=ParseFastFoodOrder(rows);return items.Count>0?items:ParseFastFoodFiscal(rows);
    }

    internal static IReadOnlyList<ReceiptItem> ParseFastFoodOrder(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return OrderCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static int? Rate(string s)
    {
        if(Search(s,@"(?:^|\s)10%$"))return 10;
        if(Search(s,@"(?:^|\s)(?:22[%Ψ]|2\.27|2\.2%|229)$"))return 22;
        return null;
    }
    private static IReadOnlyList<ReceiptItem> OrderCore(IReadOnlyList<OcrRow> rows)
    {
        var lines=Lines(rows);var norm=lines.Select(TextNormalizer.NormalizeHeader).ToArray();
        var bound=WeakNameRecovery.FindFastFoodTotal(lines);
        if(bound is null||!lines.Any(s=>Rx(@"\bBURGERKING\b",true).IsMatch(s)))return [];
        var (end,expected)=bound.Value;
        var starts=Enumerable.Range(0,end).Where(i=>Full(norm[i],@"СМЕНА\s+N\s*\d+").Success).ToArray();
        if(starts.Length!=1||!norm.Take(starts[0]).Any(s=>s.Contains("ККТ",StringComparison.Ordinal))||Rejected(norm))return [];
        int start=starts[0],stop=end;var taxes=new Dictionary<int,decimal>();
        for(int i=start+1;i<end;i++)
        {
            var m=Full(norm[i],@"СУММА НДС\s+(10|22)%\s+(\d+[.,]\d{2})\s*[₽Р]");
            if(m.Success){if(!taxes.TryAdd((int)Money(m.Groups[1].Value),Money(m.Groups[2].Value)))return [];stop=Math.Min(stop,i);}
            else if(stop!=end)return [];
        }
        if(taxes.Count==0||!(norm.Skip(end+1).Any(s=>s.Contains("ККТ",StringComparison.Ordinal))||norm.Skip(end+1).Contains("СОХРАНИТЬ ЧЕК")))return [];
        var paymentLines=norm.Skip(end+1).Where(PaymentLabel).ToArray();
        if(paymentLines.Length>1)return [];
        if(paymentLines.Length==1)
        {
            var pm=Full(paymentLines[0],@"(?:БЕЗНАЛИЧНЫМИ|НАЛИЧНЫМИ)\s*[:=]?\s*(\d+(?:[.,]\d{1,2})?)\s*[₽Р]?");
            if(!pm.Success||Money(pm.Groups[1].Value)!=expected)return [];
        }
        var items=new List<ReceiptItem>();var rates=new List<int?>();string? pending=null;
        const string vat=@"(?:НДС|22[%Ψ]|10%|2\.27|2\.2%|229)";
        const string priced=@"(?:(.*?)\s+)?(\d+)\s+(\d+(?:[.,]\d{1,2})?)\s*";
        for(int i=start+1;i<stop;i++)
        {
            string line=lines[i],n=norm[i];var m=Full(n,priced+@"[₽Р]");
            if(m.Success)
            {
                var rm=Full(line,priced+@"[₽РP]",true);if(!rm.Success)return [];
                string raw=Trim(rm.Groups[1].Value);raw=Trim(Rx(@"\s+(?:[HН]Д[СC]|22%|10%|2\.27)$",true).Replace(raw,""));
                if(pending is not null){if(raw.Length>0)return [];raw=pending;pending=null;}
                decimal qty=Money(m.Groups[2].Value),total=Money(m.Groups[3].Value);
                if(raw.Length==0||!Search(raw,@"[А-Яа-яЁё]{3,}")||qty<1||total<=0||ProductRowParser.ShouldSkipRow(TextNormalizer.NormalizeHeader(raw)))return [];
                decimal price=total/qty;if(price!=decimal.Round(price,2,MidpointRounding.ToEven))return [];
                items.Add(Item(raw,qty,price,total));rates.Add(Rate(m.Groups[1].Value));
            }
            else if(Full(n,vat).Success)
            {if(items.Count>0&&Rate(n) is int rate)rates[^1]=rate;}
            else
            {
                string raw=Trim(Rx(@"\s+(?:[HН]Д[СC]|22%|10%|2\.27|2\.2%)$",true).Replace(line,""));
                var blocks=rows[i].Blocks;
                if(blocks.Count>=2&&TextNormalizer.NormalizeHeader(blocks[^1].Text)=="229"&&blocks[^1].BoundingBox is {Length:4})
                {
                    var t=Geometry(blocks[^1]);var first=Geometry(blocks[0]);
                    bool taxColumn=rows.Skip(Math.Max(start+1,i-3)).Take(Math.Min(stop,i+4)-Math.Max(start+1,i-3)).SelectMany(r=>r.Blocks)
                        .Any(b=>b.BoundingBox is {Length:4}&&Math.Abs(Geometry(b).XMin-t.XMin)<=t.Height&&TextNormalizer.NormalizeHeader(b.Text) is "НДС" or "22%" or "10%");
                    if(taxColumn&&t.XMin>first.XMax+t.Height&&Math.Abs(t.YCenter-first.YCenter)<=.6*Math.Max(t.Height,first.Height))raw=Rx(@"\s+229$").Replace(raw,"");
                }
                string previous=items.Count>0?TextNormalizer.NormalizeHeader(items[^1].NameRaw):"",continuation=TextNormalizer.NormalizeHeader(raw);
                bool joins=(Search(continuation,@"^СТАНДАРТ")&&(previous.Contains("КАРТОФЕЛЬ",StringComparison.Ordinal)||previous.Contains("КОЛА",StringComparison.Ordinal)))
                    ||(Search(continuation,@"^[Б6]УТ\.")&&previous.EndsWith(" В",StringComparison.Ordinal))
                    ||(continuation.StartsWith("СОУСОМ ",StringComparison.Ordinal)&&previous.EndsWith(" С",StringComparison.Ordinal))
                    ||(Search(continuation,@"^ПАРМЕЗАН\b")&&previous.EndsWith(" С СОУСОМ",StringComparison.Ordinal));
                if(items.Count>0&&pending is null&&joins)
                {
                    var old=items[^1];string nameRaw=old.NameRaw+" "+raw;
                    items[^1]=new ReceiptItem{Name=FastFoodName(nameRaw),NameRaw=nameRaw,Quantity=old.Quantity,Price=old.Price,Total=old.Total,AdditionalFields=old.AdditionalFields};
                    if(Rate(n) is int rate)rates[^1]=rate;
                }
                else if(pending is null&&Search(raw,@"[А-Яа-яЁё]{3,}")&&!Search(raw,@"\d+[.,]\d{2}")&&!ProductRowParser.ShouldSkipRow(TextNormalizer.NormalizeHeader(raw)))pending=raw;
                else return [];
            }
        }
        if(pending is not null||items.Count==0)return [];
        decimal delta=expected-Sum(items);
        if(delta!=0)
        {
            var indices=Enumerable.Range(0,items.Count).Where(i=>TextNormalizer.NormalizeHeader(items[i].Name)=="СЕРВИСНЫЙ СБОР"&&items[i].Quantity==1).ToArray();
            if(indices.Length!=1)return [];
            int i=indices[0];var item=items[i];decimal old=PythonNumeric.DecimalFromFloat(item.Total),value=old+delta;
            string a=old.ToString("F2",CultureInfo.InvariantCulture),b=value.ToString("F2",CultureInfo.InvariantCulture);
            if(value<=0||a.Length!=b.Length||a.Zip(b).Count(x=>x.First!=x.Second)!=1)return [];
            items[i]=new ReceiptItem{Name=item.Name,NameRaw=item.NameRaw,Quantity=item.Quantity,Price=PythonNumeric.FloatFromDecimal(value),Total=PythonNumeric.FloatFromDecimal(value),AdditionalFields=new(){["total_raw"]=JsonSerializer.SerializeToElement(item.Total)}};
        }
        if(rates.Any(r=>!r.HasValue||!taxes.ContainsKey(r.Value)))return [];
        foreach(var (r,tax) in taxes)
        {
            var selected=items.Where((_,i)=>rates[i]==r).ToArray();
            if(Math.Abs(Sum(selected)*r/(100+r)-tax)>.01m*selected.Length)return [];
        }
        return items;
    }

    internal static IReadOnlyList<ReceiptItem> ParseFastFoodFiscal(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return FiscalCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> FiscalCore(IReadOnlyList<OcrRow> rows)
    {
        var lines=Lines(rows);var norm=lines.Select(TextNormalizer.NormalizeHeader).ToArray();var bound=WeakNameRecovery.FindFastFoodTotal(lines);
        if(bound is null)return [];
        var (end,expected)=bound.Value;
        var starts=Enumerable.Range(0,end).Where(i=>(norm[i].Contains("РЕСТОРАН",StringComparison.Ordinal)||norm[i].Contains("МЕСТО РАСЧЕТОВ",StringComparison.Ordinal))&&norm[i].Contains("БУРГЕР",StringComparison.Ordinal)).ToArray();
        if(starts.Length!=1||!norm.Skip(end+1).Any(s=>s.Contains("ККТ",StringComparison.Ordinal))||!norm.Skip(end+1).Any(s=>s.Contains("ПРИХОД",StringComparison.Ordinal))||Rejected(norm))return [];
        var payments=norm.Skip(end+1).Select(s=>Full(s,@"БЕЗНАЛИЧНЫМИ\s*[:=]?\s*(\d+[.,]\d{2})")).Where(m=>m.Success).Select(m=>Money(m.Groups[1].Value)).ToArray();
        if((!(payments.Length==1&&payments[0]==expected)&&!(payments.Length==0&&FastFoodSplitPayment(rows,end,expected)))||norm.Skip(end+1).Count(PaymentLabel)!=1)return [];
        var items=new List<ReceiptItem>();string? pending=null;
        const string pattern=@"(.*?)\s*(?:НДС|НАС|НОС)\s+(?:10|22)%\s+(\d+[.,]\d{2})\s*\*?\s*(\d+)\s*(?:ШТ|WТ|Т)\.?\s*=\s*(\d+[.,]\d{2})";
        for(int i=starts[0]+1;i<end;i++)
        {
            var m=Full(norm[i],pattern);
            if(!m.Success)
            {if(pending is not null||!Search(norm[i],@"[А-ЯЁ]{3,}")||ProductRowParser.ShouldSkipRow(norm[i]))return [];pending=lines[i];continue;}
            string raw=Trim(lines[i][..Math.Min(lines[i].Length,m.Groups[1].Length)]);
            if(pending is not null){if(raw.Length>0)return [];raw=pending;pending=null;}
            decimal price=Money(m.Groups[2].Value),qty=Money(m.Groups[3].Value),total=Money(m.Groups[4].Value);
            if(raw.Length==0||!Search(TextNormalizer.NormalizeHeader(raw),@"[А-ЯЁ]{3,}")||qty<1||price<=0||price*qty!=total)return [];
            items.Add(Item(raw,qty,price,total));
        }
        return pending is null&&items.Count>0&&Sum(items)==expected?items:[];
    }
}
