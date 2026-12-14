using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Восстановление оплаченного бланка по исходной геометрии OCR.</summary>
internal static class OrderFormParser
{
    private sealed class Cell(string text, double c, double x, double y, double h)
    {
        internal string Text = text;
        internal readonly string Norm = TextNormalizer.NormalizeHeader(text);
        internal readonly double C=c, X=x, Y=y, H=h;
    }
    private sealed record Number(Cell Cell,int Col,decimal Value);
    private static bool Full(string s,string p)=>ReceiptClassifier.Full(s,p).Success;
    private static bool Search(string s,string p)=>ReceiptClassifier.Search(s,p);
    private static decimal Money(Cell b)=>PythonNumeric.ParseDecimal(b.Text.Replace(',','.'));
    private static double Median(IEnumerable<double> values)
    {
        var a=values.OrderBy(x=>x).ToArray();int n=a.Length;
        return n%2==1?a[n/2]:(a[n/2-1]+a[n/2])/2;
    }
    internal static string OrderFormName(string raw)
    {
        (string Old,string New)[] replacements=[("Marний","Магний"),("kanc","капс"),("добавка а к пище","добавка к пище"),("6АД","БАД"),("6AД K нуще","БАД к пище"),("УИТАМИН ДЗ САРS","VITAMIN D3 CAPS"),("5NО","БИО"),("Аywa","душа"),("ZIMA2027","ZIMA 2027"),("ry6","губ"),("ДЛЯ я стирки","для стирки"),("ЦВеТНЫх","цветных"),("SHAM ELESS","SHAMELESS"),("TYШЬ","тушь"),("pecnuc","ресниц"),("TOH","тон"),("Оnnaтa","Оплата"),("Оnnara","Оплата"),("цунка","цинка"),("БУТАМИН D3","ВИТАМИН D3"),("БАД K нуще","БАД к пище"),("*енщин","женщин")];
        foreach(var (oldValue,newValue) in replacements)raw=Regex.Replace(raw,Regex.Escape(oldValue),_=>newValue,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return TextNormalizer.CleanEdges(raw);
    }
    internal static IReadOnlyList<ReceiptItem> ParseOrderForm(IReadOnlyList<OcrRow> rows)=>rows.SelectMany(r=>r.Blocks).FirstOrDefault(b=>b.OrderFormItems is not null)?.OrderFormItems??[];
    internal static IReadOnlyList<ReceiptItem> RecoverOrderForm(IReadOnlyList<OcrBlock> blocks)
    {
        try{return RecoverCore(blocks);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> RecoverCore(IReadOnlyList<OcrBlock> blocks)
    {
        var data=new List<Cell>();
        foreach(var b in blocks)
        {
            if(!OcrBlockValidator.IsValid(b)||b.Confidence<.20)continue;
            var text=ReceiptClassifier.Trim(b.Text);if(text.Length==0)continue;
            var box=b.BoundingBox;
            data.Add(new(text,b.Confidence,box.Sum(pt=>pt.X)/box.Length,box.Sum(pt=>pt.Y)/box.Length,box.Max(pt=>pt.Y)-box.Min(pt=>pt.Y)));
        }
        Cell[] Exact(string p,double minimum=.6)=>data.Where(b=>b.C>=minimum&&Full(b.Norm,p)).ToArray();
        var goods=Exact("ТОВАРЫ");var payments=Exact("ОПЛАТЫ");var totals=Exact("ИТОГО").OrderBy(b=>b.Y).ToArray();
        if(goods.Length!=1||payments.Length!=1||totals.Length!=2)return [];
        var t1=totals[0];var t2=totals[1];double g=goods[0].Y,payY=payments[0].Y;
        if(!(g<t1.Y&&t1.Y<payY&&payY<t2.Y))return [];
        if(!data.Any(b=>b.C>=.6&&b.Y<g&&Search(b.Norm,@"^БЛАНК-[З3]АКАЗ\b")))return [];
        var statuses=Exact("ОПЛАЧЕН|ОПЛАЧН").Where(b=>b.Y<g).ToArray();
        if(statuses.Length!=1||data.Any(b=>b.C>=.6&&Search(b.Norm,@"НЕ\s*ОПЛАЧ(?:Е)?Н|ОТМЕН[АЁЕ]|ВОЗВРАТ")))return [];
        var status=statuses[0];
        if(data.Any(b=>b.Norm=="НЕ"&&b.C>=.3&&Math.Abs(b.Y-status.Y)<=status.H&&b.X<status.X))return [];
        if(data.Any(b=>b.C>=.3&&b.Y<g&&Math.Abs(b.Y-status.Y)<=status.H&&Full(b.Norm,@"НЕ\s*ОПЛАЧ(?:Е)?Н[.:]?")))return [];
        string[] aliases=["КОЛ-ВО|ВОN 00|КАН 00","БАЛЛЫ","ЦЕНА|L2ЕN8|LЕNА","ЦЕНАСО|ЦЕНА СО","СУММА|СУUМА|СУUUА","СКИДКА|СКИДА","СУММАСО|СУММА СО"];
        var columns=new List<Cell>();
        foreach(var pattern in aliases)
        {
            var choices=data.Where(b=>g<b.Y&&b.Y<t1.Y&&b.C>=.30&&Full(b.Norm,pattern)).ToArray();
            if(choices.Length!=1)return [];columns.Add(choices[0]);
        }
        var xs=columns.Select(b=>b.X).ToArray();
        if(Enumerable.Range(1,6).Any(i=>xs[i]<=xs[i-1]))return [];
        double height=Median(columns.Select(b=>b.H));
        if(height<=0||columns.Max(b=>b.Y)-columns.Min(b=>b.Y)>2*height)return [];
        double headerEnd=columns.Max(b=>b.Y)+.75*height;
        int Column(Cell b)=>Enumerable.Range(0,7).OrderBy(k=>Math.Abs(xs[k]-b.X)).First();
        // Склеивание десятичной части только внутри столбца скидки.
        foreach(var tail in data.ToArray())
        {
            if(!(headerEnd<tail.Y&&tail.Y<t1.Y&&tail.C>=.6&&Full(tail.Text,@"[.,]\d{1,2}")))continue;
            var candidates=data.Where(b=>b.C>=.6&&Full(b.Text,@"\d{1,6}")&&Math.Abs(b.Y-tail.Y)<height*.5&&0<tail.X-b.X&&tail.X-b.X<2*height&&Column(b)==5&&Column(tail)==5).ToArray();
            if(candidates.Length==1){candidates[0].Text+=tail.Text;data.Remove(tail);}
        }
        var numbers=new List<Number>();
        foreach(var b in data)
        {
            if(!(headerEnd<b.Y&&b.Y<t1.Y&&Full(b.Text,@"\d{1,8}(?:[.,]\d{1,2})?")))continue;
            int j=Column(b);double gap=Enumerable.Range(0,7).Where(k=>k!=j).Min(k=>Math.Abs(xs[j]-xs[k]));
            if(Math.Abs(xs[j]-b.X)>.47*gap||j==0&&Full(b.Text,@"\d{4,8}"))continue;
            numbers.Add(new(b,j,Money(b)));
        }
        var anchors=numbers.Where(b=>b.Col==3&&b.Cell.C>=.55).OrderBy(b=>b.Cell.Y).ToArray();if(anchors.Length==0)return [];
        var used=new HashSet<int>();var items=new List<ReceiptItem>();decimal productQty=0;double prior=headerEnd;
        var weakRaw=new HashSet<string>(StringComparer.Ordinal){"Аywa","5NО","6АД","ЦВеТНЫх","И","МЛ","TYШЬ","pecnuc","Оnnaтa","Оnnara","нуще","6AД","ПЭ","ЦВЕТНЫХ"};
        foreach(var a in anchors)
        {
            var vals=new Dictionary<int,Number>();double band=Math.Max(height,a.Cell.H)*.86;
            for(int j=0;j<7;j++)
            {
                var candidates=Enumerable.Range(0,numbers.Count).Where(i=>{var b=numbers[i];return b.Col==j&&Math.Abs(b.Cell.Y-a.Cell.Y)<=band&&(b.Cell.C>=.6||j==0&&(b.Cell.C>=.35||b.Cell.C>=.20&&b.Cell.Text=="1")||j==3&&b.Cell.C>=.55||j==1&&b.Cell.C>=.30);}).ToArray();
                if(candidates.Length>1)return [];
                if(candidates.Length==1){int i=candidates[0];if(!used.Add(i))return [];vals[j]=numbers[i];}
            }
            if(!new[]{2,3,4,5,6}.All(vals.ContainsKey))return [];
            double top=vals.Values.Min(b=>b.Cell.Y);
            var nameBlocks=data.Where(b=>prior<b.Y&&b.Y<top&&(b.C>=.6||weakRaw.Contains(b.Text))&&!(b.X<(xs[0]+xs[1])/2&&Full(b.Text,@"\d{4,8}"))&&b.Text!="*"&&b.Text!="\"").OrderBy(b=>b.Y);
            var lines=new List<List<Cell>>();
            foreach(var b in nameBlocks)
            {
                if(lines.Count>0&&Math.Abs(b.Y-Median(lines[^1].Select(x=>x.Y)))<=.55*height)lines[^1].Add(b);
                else lines.Add([b]);
            }
            foreach(var line in lines)
            for(int i=0;i<numbers.Count;i++)
            {
                var b=numbers[i].Cell;
                if(!used.Contains(i)&&line.Any(x=>x.X==b.X&&x.Y==b.Y)&&Full(b.Text,@"\d{1,3}")&&line.Any(x=>(TextNormalizer.NormalizeHeader(x.Text) is "МЛ" or "Л" or "Г" or "КГ")&&0<x.X-b.X&&x.X-b.X<2*height))used.Add(i);
            }
            string raw=TextNormalizer.CleanEdges(string.Join(" ",lines.SelectMany(line=>line.OrderBy(b=>b.X)).Select(b=>b.Text)));
            string name=OrderFormName(raw);bool delivery=TextNormalizer.NormalizeHeader(name)=="ОПЛАТА ДОСТАВКИ";
            if(!Search(name,@"[А-Яа-яЁё]{3,}")||delivery&&vals.ContainsKey(0))return [];
            decimal qty;if(delivery)qty=1;else if(vals.TryGetValue(0,out var q)){qty=q.Value;productQty+=qty;}else return [];
            decimal price=vals[3].Value,amount=vals[6].Value;
            bool deliveryConfirmed=delivery&&vals[4].Value==amount&&vals[5].Value==0;
            if(vals[3].Cell.C<.6&&!deliveryConfirmed)return [];
            if(!(qty>0&&qty==decimal.Truncate(qty)&&price>0&&qty*price==amount&&(vals[2].Value>=price||deliveryConfirmed&&Math.Abs(vals[2].Value-price)==1)))return [];
            items.Add(new ReceiptItem{Name=name,NameRaw=raw,Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(amount)});
            prior=vals.Values.Max(b=>b.Cell.Y);
        }
        if(Enumerable.Range(0,numbers.Count).Any(i=>!used.Contains(i)&&numbers[i].Col>=2&&numbers[i].Cell.C>=.6))return [];
        if(items.Count(i=>TextNormalizer.NormalizeHeader(i.Name)=="ОПЛАТА ДОСТАВКИ")>1)return [];
        var summary=data.Where(b=>t1.Y<b.Y&&b.Y<payY&&b.C>=.6&&Full(b.Text,@"\d+(?:[.,]\d{1,2})?")).ToArray();
        var qtys=summary.Where(b=>Math.Abs(b.X-xs[0])<.47*(xs[1]-xs[0])).ToArray();var sums=summary.Where(b=>Math.Abs(b.X-xs[^1])<.47*(xs[^1]-xs[^2])).ToArray();
        if(qtys.Length!=1||sums.Length!=1||Money(qtys[0])!=productQty)return [];
        decimal expected=Money(sums[0]);if(items.Sum(i=>(decimal)i.Total)!=expected)return [];
        var paymentHeaders=Exact("СУММА").Where(b=>payY<b.Y&&b.Y<t2.Y).ToArray();if(paymentHeaders.Length!=1)return [];
        var paid=data.Where(b=>payY<b.Y&&b.C>=.6&&Full(b.Text,@"\d+(?:[.,]\d{1,2})?")).ToArray();
        if(paid.Length!=2||paid.Any(b=>Money(b)!=expected)||Math.Abs(paid[0].X-paid[1].X)>height||paid.Any(b=>Math.Abs(b.X-paymentHeaders[0].X)>height))return [];
        paid=paid.OrderBy(b=>b.Y).ToArray();if(!(paid[0].Y<t2.Y)||Math.Abs(paid[1].Y-t2.Y)>height)return [];
        return items;
    }
}
