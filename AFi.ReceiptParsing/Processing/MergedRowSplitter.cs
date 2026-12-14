using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Разделение склеенных строк только в товарной зоне.</summary>
internal static class MergedRowSplitter
{
    private const RegexOptions Options = RegexOptions.CultureInvariant;
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private const string Quantity = @"(?<![\w.,])(?<num>[0-9ОOоo]+(?:[.,][0-9ОOоoВBвb]+)?)\s*(?<unit>О?Ш[ТTГ]|[WwVv][TtRrГгFf]|[UuИи][TtТт]|[TtТт]|КГ|KГ|KΓ|KG|KX|КХ|KХ|КX|ГР|Г|G)\.?(?<mult>\s*[XХ×*](?![\w])|(?=$|\s|[.,;:]))";
    private const string Price = @"(\d+\.\d{1,2})(?![.,\d])(?!\s*(?:КГ|KГ|KΓ|KG|ГР|Г|G|МЛ|ML|Л|L)(?![\w]))";
    private const string Vat = @"\s*(?:[НH][АA][СCсc]|[НH][Дд][СCcс])\s*\d+\s*[%]?\.?\s*";
    private static readonly string[] EndMarkers = ["ИТОГ","ИТОГО","МТОГ","НТОГ","К ОПЛАТЕ","БЕЗНАЛ","НАЛИЧ","ПОЛУЧЕНО","СДАЧА","СУММА(РУБ)","СУММА РУБ","CYMMA РУБ","КАССИР","СНО:","ФП:","ФД:","ФН:"];
    private static readonly HashSet<string> Labels = new(StringComparer.Ordinal) {"НАИМЕНОВАНИЕ","НАЙМЕНОВАНИЕ","НАИМ. ПР.","НАИМ ПР","НДС","НАС","КОЛ-ВО","КОЛИЧ.","КОЛИЧЕСТВО","ЦЕНА","СТОИМОСТЬ"};
    private static string Trim(string s)
    {
        int a=0,b=s.Length; while(a<b&&PythonUnicode.IsSpace(s[a])) a++; while(b>a&&PythonUnicode.IsSpace(s[b-1])) b--; return s[a..b];
    }
    private static Match Full(string s,string p,bool ignoreCase=true) => Regex.Match(s,@"\A(?:"+p.Replace(@"\s",Space)+@")\z",Options|(ignoreCase?RegexOptions.IgnoreCase:RegexOptions.None));
    private static string Line(IEnumerable<OcrBlock> b)=>string.Join(" ",b.Select(x=>x.Text));
    private static string Normal(OcrBlock b)=>Trim(TextNormalizer.NormalizeOcr(b.Text));
    internal static double X(OcrBlock b)=>b.LogicalXMin??OcrGeometry.GetBounds(b).XMin;
    private static double Y(OcrBlock b)=>PythonNumeric.SumCompensated(b.BoundingBox.Select(p=>p.Y))/4;
    private static bool IsQuantity(OcrBlock b)=>Full(Normal(b),Quantity).Groups["mult"].Value.Length>0;
    private static bool IsPrice(OcrBlock b)=>Full(Trim(b.Text),Price).Success;
    private static bool IsVat(OcrBlock b)=>Full(b.Text,Vat).Success || (b.Text.EndsWith('\n')&&Full(b.Text[..^1],Vat).Success);
    private static bool IsName(OcrBlock b)=>Regex.Matches(b.Text,@"[А-Яа-яA-Za-z]",Options).Count>=5&&!IsVat(b);
    private static OcrRow Row(IEnumerable<OcrBlock> b)=>new(){Blocks=b.ToArray()};
    private static bool Confirm(IEnumerable<OcrBlock> group,Func<string,ReceiptItem?> parseProductRow)
    {
        var item=parseProductRow(Line(group));
        return item is not null&&item.Name!="Товар"&&item.Price>0&&Math.Abs(item.Quantity*item.Price-item.Total)<=.01;
    }
    private static bool ValidProduct(IReadOnlyList<OcrBlock> group,OcrBlock anchor,Func<string,ReceiptItem?> parseProductRow,bool header)
    {
        var names=group.Where(b=>X(b)<X(anchor)&&IsName(b)).ToArray();
        var prices=group.Where(b=>X(b)>X(anchor)&&IsPrice(b)).ToArray();
        if(names.Length!=1||prices.Length!=2) return false;
        if(header&&(group.Count<4||group.Any(b=>Math.Abs(Y(b)-Y(anchor))>7))) return false;
        if(group.Any(b=>!names.Contains(b)&&!prices.Contains(b)&&!ReferenceEquals(b,anchor)&&!IsVat(b))) return false;
        return Confirm(group,parseProductRow);
    }
    internal static IReadOnlyList<OcrRow> SplitProductRow(OcrRow row,Func<string,ReceiptItem?> parseProductRow)
    {
        ArgumentNullException.ThrowIfNull(parseProductRow);
        var quantities=row.Blocks.Where(IsQuantity).ToArray();
        var totals=row.Blocks.Where(b=>!IsQuantity(b)&&Full(TextNormalizer.NormalizeHeader(Normal(b)),@"(?:ИТОГ(?:О)?|МТОГ|НТОГ|К ОПЛАТЕ)(?:\s|[:.,])*",false).Success).ToArray();
        if(quantities.Length==0||totals.Length>1||quantities.Length+totals.Length<2) return [row];
        var anchors=quantities.Concat(totals).OrderBy(Y).ToArray();
        if(totals.Length>0&&!ReferenceEquals(anchors[^1],totals[0])) return [row];
        if(quantities.Max(X)-quantities.Min(X)>15) return [row];
        if(anchors.Zip(anchors.Skip(1)).Any(p=>Y(p.Second)-Y(p.First)<8)) return [row];
        var groups=anchors.Select(_=>new List<OcrBlock>()).ToArray();
        foreach(var b in row.Blocks)
        {
            var order=anchors.Select((a,i)=>(Index:i,Distance:Math.Abs(Y(b)-Y(a)))).OrderBy(v=>v.Distance).ToArray();
            if(order[0].Distance>7||order[1].Distance-order[0].Distance<2) return [row];
            groups[order[0].Index].Add(b);
        }
        var result=new List<OcrRow>();
        for(int i=0;i<anchors.Length;i++)
        {
            var group=groups[i].OrderBy(X).ToArray(); var anchor=anchors[i];
            if(totals.Contains(anchor)) { if(group.Length!=2||!group.Any(b=>!ReferenceEquals(b,anchor)&&IsPrice(b))) return [row]; }
            else if(!ValidProduct(group,anchor,parseProductRow,false)) return [row];
            result.Add(Row(group));
        }
        return result;
    }
    internal static IReadOnlyList<OcrRow> SplitHeaderProductRow(OcrRow row,Func<string,ReceiptItem?> parseProductRow)
    {
        ArgumentNullException.ThrowIfNull(parseProductRow);
        var header=row.Blocks.Where(b=>Labels.Contains(Trim(TextNormalizer.NormalizeHeader(b.Text)))).ToArray();
        if(header.Length<3||!TotalMarkerRecovery.IsProductZoneHeader(Line(header))) return [row];
        var rest=row.Blocks.Where(b=>!header.Contains(b)).ToArray();
        if(rest.Length==0) return [row];
        var expanded=new List<OcrBlock>();
        foreach(var b in rest)
        {
            string text=Normal(b); var m=Regex.Match(text,@"\A(?:"+Quantity.Replace(@"\s",Space)+@")",Options|RegexOptions.IgnoreCase);
            if(m.Success&&m.Groups["mult"].Value.Length>0&&Full(Trim(text[m.Length..]),Price).Success)
            {
                expanded.Add(b.CopyForProcessing(text:Trim(text[..m.Length])));
                expanded.Add(b.CopyForProcessing(text:Trim(text[m.Length..]),logicalX:X(b)+1));
            }
            else expanded.Add(b);
        }
        var groups=SplitProductRow(Row(expanded),parseProductRow);
        foreach(var group in groups)
        {
            var q=group.Blocks.Where(IsQuantity).ToArray();
            if(q.Length!=1||!ValidProduct(group.Blocks,q[0],parseProductRow,true)) return [row];
        }
        return new[]{Row(header)}.Concat(groups).ToArray();
    }
    internal static IReadOnlyList<OcrRow> SplitMergedProductRows(IReadOnlyList<OcrRow> rows,Func<string,ReceiptItem?> parseProductRow)
    {
        ArgumentNullException.ThrowIfNull(parseProductRow);
        var result=new List<OcrRow>(); bool inZone=false;
        for(int i=0;i<rows.Count;i++)
        {
            var row=rows[i]; string text=Line(row.Blocks);
            if(!inZone)
            {
                if(TotalMarkerRecovery.IsProductZoneHeader(text)) { result.AddRange(SplitHeaderProductRow(row,parseProductRow)); inZone=true; }
                else result.Add(row);
                continue;
            }
            result.AddRange(SplitProductRow(row,parseProductRow));
            if(EndMarkers.Any(m=>TextNormalizer.NormalizeHeader(text).Contains(m,StringComparison.Ordinal))) {result.AddRange(rows.Skip(i+1));break;}
        }
        return result;
    }
}
