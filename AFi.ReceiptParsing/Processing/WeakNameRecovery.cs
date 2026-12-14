using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Восстановление слабых названий. Входные блоки уже валидированы.</summary>
internal static class WeakNameRecovery
{
    private const RegexOptions Options = RegexOptions.CultureInvariant;
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Match Full(string text, string pattern, bool ignoreCase = false) =>
        Regex.Match(text, @"\A(?:" + pattern.Replace(@"\s", Space) + @")\z", Options | (ignoreCase ? RegexOptions.IgnoreCase : RegexOptions.None));
    private static string Label(OcrBlock b) => TextNormalizer.NormalizeHeader(b.Text);
    private static string RawLine(OcrRow r) => string.Join(" ", r.Blocks.Select(b => b.Text));
    private static string Line(OcrRow r) => TextNormalizer.NormalizeHeader(RawLine(r));
    private static OcrBounds Geometry(OcrBlock b) => OcrGeometry.GetBounds(b) with
    { YCenter = PythonNumeric.SumCompensated(b.BoundingBox.Select(p => p.Y)) / 4 };
    private static OcrBlock Copy(OcrBlock b, string? text = null, bool nameRecovered = false, string? purchaseRaw = null) => new()
    {
        Text = text ?? b.Text, Confidence = b.Confidence, BoundingBox = (OcrPoint[])b.BoundingBox.Clone(),
        IntegerCoordinateMask = b.IntegerCoordinateMask, TextRaw = b.TextRaw, HeaderRecovered = b.HeaderRecovered,
        MarkerRecovered = b.MarkerRecovered, ConfirmedTotal = b.ConfirmedTotal,
        NameRecovered = nameRecovered || b.NameRecovered, PurchaseNameRaw = purchaseRaw ?? b.PurchaseNameRaw
    };
    private static readonly string[] SkipStarts = ["СКИДКА","CКИДКА","CKИДKA","БОНУС","БАЛАНС","ВКЛЮЧАЯ","СУММ","СУМН","CYMM","CУM","СУМА","КОМИССИЯ"];
    private static readonly string[] SkipContains = ["БЕЗНАЛ","НАЛИЧ","ОПЛАТ","СДАЧА","ПОЛУЧЕНО"];
    private static readonly string[] EndMarkers = ["ИТОГ","ИТОГО","МТОГ","НТОГ","К ОПЛАТЕ","БЕЗНАЛ","НАЛИЧ","ПОЛУЧЕНО","СДАЧА","СУММА(РУБ)","СУММА РУБ","CYMMA РУБ","КАССИР","СНО:","ФП:","ФД:","ФН:"];
    private static bool NameAllowed(string name) => Full(name,@"[А-ЯЁ]{3,}").Success &&
        !SkipStarts.Any(s=>name.StartsWith(s,StringComparison.Ordinal)) &&
        !SkipContains.Any(s=>name.Contains(s,StringComparison.Ordinal)) &&
        !TotalMarkerRecovery.IsProductZoneHeader(name) && !EndMarkers.Any(s=>name.Contains(s,StringComparison.Ordinal));

    // Обязательные зависимости: тот же товарный парсер и тот же анализ количества,
    // которые будут перенесены в 9.7. Не используем эвристику вместо подтверждения.
    internal static IReadOnlyList<OcrRow> RecoverWeakProductNames(IReadOnlyList<OcrRow> rows,
        IReadOnlyList<OcrBlock> weak, Func<string,(bool Found,double Quantity)> purchaseQuantity,
        Func<string,IReadOnlyList<double>> extractPrices,
        Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>> parseProducts)
    {
        ArgumentNullException.ThrowIfNull(purchaseQuantity); ArgumentNullException.ThrowIfNull(extractPrices);
        ArgumentNullException.ThrowIfNull(parseProducts);
        try { return ProductCore(rows,weak,purchaseQuantity,extractPrices,parseProducts); }
        catch (OverflowException) { return rows; }
        catch (FormatException) { return rows; }
    }
    private static IReadOnlyList<OcrRow> ProductCore(IReadOnlyList<OcrRow> rows,IReadOnlyList<OcrBlock> weak,
        Func<string,(bool Found,double Quantity)> purchaseQuantity, Func<string,IReadOnlyList<double>> extractPrices,
        Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>> parseProducts)
    {
        var lines=rows.Select(Line).ToArray();
        if(!lines.Take(3).Any(t=>t.Contains("ЧЕК/ПРИХОД",StringComparison.Ordinal))) return rows;
        var headers=Enumerable.Range(0,Math.Min(5,lines.Length)).Where(i=>Regex.IsMatch(lines[i],@"Д[О0] СКИДКИ",Options)&&lines[i].Contains("ИТОГО",StringComparison.Ordinal)).ToArray();
        if(headers.Length!=1) return rows;
        int end=Array.FindIndex(lines,t=>Full(t,@"ИТОГ(?:О)? \d+\.\d{2}").Success);
        if(end<0||end+1>=rows.Count) return rows;
        var pay=Full(lines[end+1],@"[Б6]ЕЗНАЛИЧНЫМИ (\d+\.\d{2}) НАЛИЧНЫМИ 0\.00");
        if(!pay.Success) return rows;
        decimal expected=PythonNumeric.ParseDecimal(pay.Groups[1].Value);
        if(expected!=PythonNumeric.ParseDecimal(lines[end][(lines[end].LastIndexOf(' ')+1)..])) return rows;
        var result=rows.ToArray(); var used=new HashSet<OcrBlock>(ReferenceEqualityComparer.Instance);
        for(int i=headers[0]+1;i<end-1;i++)
        {
            var row=rows[i].Blocks;
            if(row.Count!=1||!Full(row[0].Text,@"1\s*(?:КГ|KГ|KΓ|KG)",true).Success) continue;
            string calc=TextNormalizer.NormalizeOcr(RawLine(rows[i+1]));
            var prices=extractPrices(calc); var q=purchaseQuantity(calc);
            if(!q.Found||prices.Count!=3||!Regex.IsMatch(calc,@"^(?:НДС|HAC|НАС)"+Space+@"*\d",Options|RegexOptions.IgnoreCase)) continue;
            if(!double.IsFinite(q.Quantity)||prices.Any(v=>!double.IsFinite(v))) continue;
            if(Math.Abs(PythonNumeric.DecimalFromFloat(q.Quantity)*PythonNumeric.DecimalFromFloat(prices[^2])-PythonNumeric.DecimalFromFloat(prices[^1]))>.01m) continue;
            var g=Geometry(row[0]);
            var candidates=weak.Where(b=>{var w=Geometry(b);return NameAllowed(Label(b))&&0<=g.XMin-w.XMax&&g.XMin-w.XMax<=.5*g.Height&&Math.Abs(w.YCenter-g.YCenter)<=.5*g.Height&&.5*g.Height<=w.Height&&w.Height<=1.5*g.Height;}).ToArray();
            if(candidates.Length!=1) continue;
            if(!used.Add(candidates[0])) return rows;
            result[i]=new OcrRow{Blocks=new[]{Copy(candidates[0],nameRecovered:true)}.Concat(row).ToArray()};
        }
        var before=parseProducts(rows); var after=parseProducts(result);
        if(after.Count==0||before.Count!=after.Count||!before.Select(i=>(i.Quantity,i.Price,i.Total)).SequenceEqual(after.Select(i=>(i.Quantity,i.Price,i.Total)))) return rows;
        if(after.Any(i=>!double.IsFinite(i.Total))||PythonNumeric.SumDecimal(after.Select(i=>PythonNumeric.DecimalFromFloat(i.Total)))!=expected) return rows;
        if(before.Zip(after).Any(p=>p.First.Name!=p.Second.Name&&p.First.Name!="Товар")) return rows;
        return result;
    }

    internal static IReadOnlyList<OcrRow> RecoverWeakPurchaseName(IReadOnlyList<OcrRow> rows,
        IReadOnlyList<OcrBlock> weak, Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>> parseMultilinePurchase)
    {
        ArgumentNullException.ThrowIfNull(parseMultilinePurchase);
        var items=parseMultilinePurchase(rows);
        if(items.Count!=1||TextNormalizer.NormalizeHeader(items[0].Name)!="ВХОДНОЙ") return rows;
        for(int i=0;i<rows.Count-1;i++)
        {
            var row=rows[i].Blocks;
            if(row.Count!=1||Label(row[0])!="ВХОДНОЙ") continue;
            var b=row[0]; var g=Geometry(b); double h=g.Height;
            if(h<=0) continue;
            var candidates=weak.Where(w=>{var v=Geometry(w);return Math.Abs(v.YCenter-g.YCenter)<=h*.35&&-h*.4<=v.XMin-g.XMax&&v.XMin-g.XMax<=h*.7;}).ToArray();
            if(candidates.Length!=1||!Full(Label(candidates[0]),@"(?:1\s+)?[Б6]ИЛЕТ").Success) continue;
            var repaired=rows.ToArray(); repaired[i]=new OcrRow{Blocks=[Copy(b,"Входной билет",purchaseRaw:b.Text+" "+candidates[0].Text)]};
            if(parseMultilinePurchase(repaired).Count>0) return repaired;
        }
        return rows;
    }

    internal static (int Index,decimal Total)? FindFastFoodTotal(IEnumerable<string> lines)
    {
        try
        {
            var found=lines.Select((line,i)=>(Index:i,Match:Full(TextNormalizer.NormalizeHeader(line),@"ИТОГ(?:О)?\s*[:=]?\s*(\d+(?:[.,]\d{1,2})?)\s*[₽Р]?"))).Where(x=>x.Match.Success).ToArray();
            if(found.Length!=1) return null;
            decimal total=PythonNumeric.ParseDecimal(found[0].Match.Groups[1].Value.Replace(',','.'));
            return total>0?(found[0].Index,total):null;
        }
        catch(FormatException){return null;} catch(OverflowException){return null;}
    }
    // Вызывается только для fastfood после классификации (9.5).
    internal static IReadOnlyList<OcrRow> RecoverFastFoodNames(IReadOnlyList<OcrRow> rows,IReadOnlyList<OcrBlock> blocks)
    {
        var lines=rows.Select(Line).ToArray(); var bound=FindFastFoodTotal(lines);
        if(bound is null) return rows;
        int end=bound.Value.Index;
        var starts=Enumerable.Range(0,end).Where(i=>lines[i].Contains("БУРГЕР",StringComparison.Ordinal)&&(lines[i].Contains("МЕСТО РАСЧЕТОВ",StringComparison.Ordinal)||lines[i].Contains("РЕСТОРАН",StringComparison.Ordinal))).ToArray();
        if(starts.Length!=1||!lines.Skip(end+1).Any(t=>t.Contains("ККТ",StringComparison.Ordinal))||!lines.Skip(end+1).Any(t=>t.Contains("ПРИХОД",StringComparison.Ordinal))) return rows;
        var result=rows.ToArray(); var used=new HashSet<OcrBlock>(ReferenceEqualityComparer.Instance);
        for(int i=starts[0]+1;i<end;i++)
        {
            var row=rows[i].Blocks; string text=lines[i]; string[] variants;
            if(Full(text,@"ЭВЕРВЕСС КОЛА СТАНДАРТ 0[,.]5").Success) variants=["ВУШНЯ","ВИШНЯ"];
            else if(text.Contains("КУРИНЫЙ",StringComparison.Ordinal)&&text.EndsWith(" С",StringComparison.Ordinal)) variants=["СЫРОМ"];
            else if(Regex.IsMatch(text,@"^\(\d+WТ\.\)",Options)) variants=["НАГГЕТСЬ","НАГГЕТСЫ","НАГГЕТСВ"];
            else continue;
            var matches=blocks.Where(b=>b.Confidence>=.45&&b.Confidence<.6&&variants.Contains(Label(b),StringComparer.Ordinal)&&row.Any(a=>{var v=Geometry(b);var g=Geometry(a);double h=.55*Math.Max(v.Height,g.Height);return Math.Abs(v.YCenter-g.YCenter)<=h&&Math.Min(Math.Abs(v.XMin-g.XMax),Math.Abs(v.XMax-g.XMin))<=h;})).ToArray();
            if(matches.Length!=1) continue;
            if(!used.Add(matches[0])) return rows;
            result[i]=new OcrRow{Blocks=row.Append(Copy(matches[0])).OrderBy(b=>Geometry(b).XMin).ToArray()};
        }
        return result;
    }
}
