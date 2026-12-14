using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Строгое восстановление повреждённых товарных таблиц по правилам Python.</summary>
internal static class DamagedTableRecovery
{
    private const string Money = @"(\d+[.,]\d{2})";
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Pattern(string p) => new(p.Replace(@"\s",Space),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Quantity=Pattern(@"(?<![\w.,])(?<num>[0-9ОOоo]+(?:[.,][0-9ОOоoВBвb]+)?)\s*(?<unit>О?Ш[ТTГ]|[WwVv][TtRrГгFf]|[UuИи][TtТт]|[TtТт]|КГ|KГ|KΓ|KG|KX|КХ|KХ|КX|ГР|Г|G)\.?(?<mult>\s*[XХ×*](?![\w])|(?=$|\s|[.,;:]))");
    private static readonly Regex Vat=Pattern(@"НДС\s*\d+[ОOо0]*\s*[%ЪъЬь]?\.?");
    private static readonly Regex VatFallback=Pattern(@"\b[НH][АA][СCсc]\s*\d+\s*[%]?|\bНДС\s*\d+\s*[%]?");
    private static readonly HashSet<string> WeightUnits=new(StringComparer.Ordinal){"КГ","KГ","KΓ","KG","KX","КХ","KХ","КX","ГР","Г","G"};
    private static string Raw(OcrRow row)=>string.Join(" ",row.Blocks.Select(b=>b.Text));
    private static string Header(string s)=>TextNormalizer.NormalizeHeader(s);
    private static Match Full(string s,string p,bool ignoreCase=false)=>ReceiptClassifier.Full(s,p,ignoreCase);
    private static decimal D(string s)=>ReceiptAmounts.ParseExactAmount(s);
    private static decimal D(double d)=>PythonNumeric.DecimalFromFloat(d);
    private static double F(decimal d)=>PythonNumeric.FloatFromDecimal(d);
    private static OcrBounds G(OcrBlock b)=>OcrGeometry.GetBounds(b) with {YCenter=PythonNumeric.SumCompensated(b.BoundingBox.Select(p=>p.Y))/4};
    private static string Fixed(decimal d)=>d.ToString("F2",CultureInfo.InvariantCulture);
    private static void Validate(Func<IReadOnlyList<OcrRow>,decimal,bool> p,Func<IReadOnlyList<OcrRow>,bool> t)
    {ArgumentNullException.ThrowIfNull(p);ArgumentNullException.ThrowIfNull(t);}

    internal static IReadOnlyList<ReceiptItem> RecoverDiscountTable(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,decimal,bool> confirmPriceFirst,Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax)
    {
        Validate(confirmPriceFirst,confirmInlineTax);
        try{return Discount(rows,confirmPriceFirst,confirmInlineTax);}
        catch(OverflowException){return [];}
        catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> Discount(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,decimal,bool> p,Func<IReadOnlyList<OcrRow>,bool> t)
    {
        var lines=rows.Select(r=>ReceiptClassifier.Trim(Header(Raw(r)))).ToArray();
        for(int index=0;index<lines.Length;index++)
        {
            if(!lines.Take(index).Any(s=>Full(s,@"(?:КАССОВЫЙ\s+)?ЧЕК\s*/\s*ПРИХОД").Success))continue;
            bool damaged=Full(lines[index],@"Д[О0]\s+СКИДКИ\s+СКИДКА\s+ИТОГО").Success;
            bool split=Full(lines[index],@"ЦЕНА ДО СКИДКИ\s+СКИДКА\s+(?:ЦЕНА|UЕНА)(?: КОЛ-ВО)?").Success&&index+1<lines.Length&&lines[index+1]=="ИТОГО";
            if(!damaged&&!split)continue;
            int start=index+(split?2:1);
            var ends=Enumerable.Range(start,lines.Length-start).Select(j=>(Index:j,Match:Full(lines[j],@"ИТОГ(?:О)?\s*[:.]?\s*(\d+\.\d{2})"))).Where(x=>x.Match.Success).ToArray();
            if(ends.Length!=1)continue;
            int end=ends[0].Index;decimal total=D(ends[0].Match.Groups[1].Value);
            if(end+1>=lines.Length)continue;
            var payment=Full(lines[end+1],@"[Б6]ЕЗНАЛИЧНЫМИ\s+(\d+\.\d{2})\s+НАЛИЧНЫМИ\s+0\.00");
            if(!payment.Success||D(payment.Groups[1].Value)!=total)continue;
            var calculations=new List<(double Quantity,double Price,double Total)>();bool valid=true;
            for(int j=start;j<end;j++)
            {
                string text=TextNormalizer.NormalizeOcr(Raw(rows[j]));var prices=ReceiptAmounts.ExtractPrices(text);
                if(prices.Count==0)continue;
                var q=PurchaseQuantityParser.Parse(text);
                if(q.Match is null||prices.Count!=3||!Pattern(@"^(?:НДС|HAC|НАС)\s*\d").IsMatch(text)||Math.Abs(D(q.Quantity)*D(prices[^2])-D(prices[^1]))>.01m)
                {valid=false;break;}
                calculations.Add((q.Quantity,prices[^2],prices[^1]));
            }
            if(!valid||calculations.Count<2||PythonNumeric.SumDecimal(calculations.Select(c=>D(c.Total)))!=total)continue;
            var repaired=rows.Take(index).Concat(new[]{new OcrRow{Blocks=[rows[index].Blocks[0].CopyForProcessing(text:"ЦЕНА ДО СКИДКИ")]}}).Concat(rows.Skip(start)).ToArray();
            var items=ProductTableParser.ParseProducts(repaired,p,t);
            if(items.Select(i=>(i.Quantity,i.Price,i.Total)).SequenceEqual(calculations))return items;
        }
        return [];
    }

    internal static IReadOnlyList<ReceiptItem> RecoverStandardTable(IReadOnlyList<OcrRow> rows,IReadOnlyList<OcrBlock> weak,
        Func<IReadOnlyList<OcrRow>,decimal,bool> confirmPriceFirst,Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax)
    {
        Validate(confirmPriceFirst,confirmInlineTax);
        try{return Standard(rows,weak,confirmPriceFirst,confirmInlineTax);}
        catch(OverflowException){return [];}
        catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> Standard(IReadOnlyList<OcrRow> rows,IReadOnlyList<OcrBlock> weak,
        Func<IReadOnlyList<OcrRow>,decimal,bool> p,Func<IReadOnlyList<OcrRow>,bool> t)
    {
        var header=TableHeaderRecovery.FindStandardTableHeader(rows,weak);if(header is null)return [];
        int start=header.Value.RowIndex;
        var lines=rows.Select(ReceiptClassifier.RowText).Select(Header).ToArray();
        var totals=lines.Select((s,i)=>(Index:i,Match:Full(s,@"ИТОГ(?:О)?(?:\s|[:.])*(?:"+Money+@")?"))).Where(x=>x.Match.Success).ToArray();
        var payments=lines.Select((s,i)=>(Index:i,Match:Full(s,@"(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИЧНЫМИ(?:\s|[:.])*(?:"+Money+@")?"))).Where(x=>x.Match.Success).ToArray();
        if(totals.Length!=1||payments.Length!=1||lines.Any(s=>ReceiptClassifier.Search(s,@"(?<!БЕЗ)\bНАЛИЧНЫМИ\b|ВОЗВРАТ|ОТМЕНА")))return [];
        int end=totals[0].Index,pay=payments[0].Index;
        if(!(start<end&&end<pay&&pay<=end+5)||!lines.Skip(end+1).Take(pay-end-1).Any(s=>s.Contains("НАЛОГИ",StringComparison.Ordinal)))return [];
        (decimal? Amount,int Boundary) Amount(int i,Match m)
        {
            if(m.Groups[1].Length>0)return (D(m.Groups[1].Value),i);
            if(i>0){var v=Full(lines[i-1],@"[. ]*"+Money);if(v.Success)return(D(v.Groups[1].Value),i-1);}
            return(null,i);
        }
        var (expected,boundary)=Amount(end,totals[0].Match);var (paid,_)=Amount(pay,payments[0].Match);
        if(!expected.HasValue||expected.Value<=0||paid!=expected||ReceiptTotalResolver.FindTotal(rows,p,t).Amount!=F(expected.Value))return [];
        var choices=new List<List<ReceiptItem>>();var used=new HashSet<OcrBlock>(ReferenceEqualityComparer.Instance);
        foreach(var row in rows.Skip(start+1).Take(boundary-start-1))
        {
            string raw=Raw(row);if(Full(raw,@"\[[A-Za-zА-Яа-я][+tT]\]\s*\d+").Success)continue;
            string text=TextNormalizer.NormalizeOcr(raw);var qs=Quantity.Matches(text).Where(m=>m.Groups["mult"].Length>0).ToArray();
            if(qs.Length!=1)return [];
            var q=qs[0];decimal qty=D(string.Concat(q.Groups["num"].Value.Select(c=>c is 'О' or 'O' or 'о' or 'o'?'0':c is 'В' or 'B' or 'в' or 'b'?'8':c)));
            if(qty<=0||(!WeightUnits.Contains(q.Groups["unit"].Value.ToUpperInvariant())&&qty!=decimal.Truncate(qty)))return [];
            var pair=Full(text[(q.Index+q.Length)..],@"\s*"+Money+@"\s+([0-9Jj]+[.,][0-9]{2})\s*");
            if(!pair.Success)return [];
            decimal price=D(pair.Groups[1].Value);string token=pair.Groups[2].Value;
            string? damaged=Full(token,@"\d[Jj][.,]\d{2}").Success?token:null;
            if(damaged is null&&!Full(token,Money).Success)return [];
            decimal? total=damaged is null?D(token):null;
            if(price<=0||(total.HasValue&&total.Value<=0))return [];
            string prefix=ReceiptClassifier.Trim(text[..q.Index]);
            if(prefix.Length==0)
            {
                if(row.Blocks.Count==0)return [];
                var g=G(row.Blocks[0]);var candidates=weak.Where(b=>{var a=G(b);return a.XMin<a.XMax&&a.XMax<=g.XMin&&g.XMin-a.XMax<=g.Height&&Math.Abs(a.YCenter-g.YCenter)<=.5*g.Height&&.5*g.Height<=a.Height&&a.Height<=1.5*g.Height&&Full(b.Text,@".*[А-Яа-я]{4,}.*(?:НДС|НАС|HAC)\s*\d{2}[%]?",true).Success;}).ToArray();
                if(candidates.Length!=1||!used.Add(candidates[0]))return [];
                prefix=candidates[0].Text;
            }
            string name=TextNormalizer.CleanEdges(VatFallback.Replace(Vat.Replace(TextNormalizer.NormalizeOcr(prefix),""),""));
            if(!ReceiptClassifier.Search(name,@"[А-Яа-я]{3}")||ProductRowParser.ShouldSkipRow(Header(name)))return [];
            string fixedName=Pattern(@"^(?:КЕРТОФЕЛЬНЫЕ|КАРТОФЕЛЬНЫЕ) ЧИПС[НЫ]\b").Replace(ReceiptNameCorrector.FixName(name),"КАРТОФЕЛЬНЫЕ ЧИПСЫ");
            foreach(var (wrong,right) in new[]{("ИСГУРТ ПИТЬЕВОЙ","ЙОГУРТ ПИТЬЕВОЙ"),("КСКТЕЙЛЬ МОЛОЧНЫ","КОКТЕЙЛЬ МОЛОЧНЫЙ"),("ТЕСТО СПОЕНОЕ","ТЕСТО СЛОЕНОЕ"),("ФИПЕ ЦЫПЛЕНКА","ФИЛЕ ЦЫПЛЕНКА"),("ЧЕБУПИЦЦА ПЕПЛЕРОНИ","ЧЕБУПИЦЦА ПЕППЕРОНИ")})
                if(fixedName.StartsWith(wrong,StringComparison.Ordinal))fixedName=right+fixedName[wrong.Length..];
            decimal Calc(decimal value)=>PythonNumeric.MultiplyAndQuantizeCents(qty,value);
            var opts=new List<ReceiptItem>();
            void Add(decimal a,decimal b)
            {
                var extra=new Dictionary<string,JsonElement>();
                if(a!=price)extra["price_raw"]=JsonSerializer.SerializeToElement(F(price));
                if(damaged is not null)extra["total_raw_text"]=JsonSerializer.SerializeToElement(damaged);
                else if(b!=total!.Value)extra["total_raw"]=JsonSerializer.SerializeToElement(F(total.Value));
                opts.Add(new ReceiptItem{Name=fixedName,NameRaw=name,Quantity=F(qty),Price=F(a),Total=F(b),AdditionalFields=extra.Count==0?null:extra});
            }
            decimal calc=Calc(price);
            if(damaged is not null)
            {
                string candidate=Fixed(calc),a=damaged.Replace(',','.').ToUpperInvariant();
                if(Full(candidate,@"\d{2,3}\.\d{2}").Success&&candidate[0]==a[0]&&candidate[^3..]==a[^3..])Add(price,calc);
            }
            else if(calc==total)Add(price,total.Value);
            else
            {
                string a=Fixed(total!.Value),b=Fixed(calc);var ap=a.Split('.');var bp=b.Split('.');
                if((a.Length==b.Length&&a.Zip(b).Count(c=>c.First!=c.Second)==1)||(ap[1]==bp[1]&&(bp[0].Length-ap[0].Length is 1 or 2)&&bp[0].Contains(ap[0],StringComparison.Ordinal)))Add(price,calc);
                a=Fixed(price);
                for(int j=0;j<a.Length;j++)
                {
                    if(!char.IsAsciiDigit(a[j]))continue;
                    foreach(char digit in "0123456789")
                    {
                        if(digit==a[j]||(j==0&&digit=='0'&&a.Split('.')[0].Length>1))continue;
                        decimal value=D(a[..j]+digit+a[(j+1)..]);if(value>0&&Calc(value)==total)Add(value,total.Value);
                    }
                }
            }
            if(opts.Count==0)return [];
            choices.Add(opts);
        }
        if(choices.Count<2||choices.Count(c=>c.Count>1)>8)return [];
        int combinations=1;foreach(var c in choices){if(c.Count>4096/combinations)return [];combinations*=c.Count;}
        // Итеративное декартово произведение: не расходует стек на длинных чеках.
        ReceiptItem[]? winner=null;var indices=new int[choices.Count];
        for(int k=0;k<combinations;k++)
        {
            var selected=choices.Select((c,i)=>c[indices[i]]).ToArray();
            if(PythonNumeric.SumDecimal(selected.Select(i=>D(i.Total)))==expected)
            {if(winner is not null)return [];winner=selected;}
            for(int j=indices.Length-1;j>=0;j--){if(++indices[j]<choices[j].Count)break;indices[j]=0;}
        }
        return winner??[];
    }
}
