using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Подтверждение однопозиционной покупки со скидкой по исходной геометрии.</summary>
internal static class DiscountTotalRecovery
{
    private static string Label(OcrBlock b) => ReceiptClassifier.Trim(TextNormalizer.NormalizeHeader(b.Text));
    private static bool Full(OcrBlock b,string p) => ReceiptClassifier.Full(Label(b),p).Success;
    private static OcrBounds G(OcrBlock b) => OcrGeometry.GetBounds(b) with
        { YCenter=PythonNumeric.SumCompensated(b.BoundingBox.Select(p=>p.Y))/4 };
    private static decimal Amount(OcrBlock b)=>ReceiptAmounts.ParseExactAmount(Label(b));

    internal static DiscountConfirmation? RecoverDiscountTotal(IReadOnlyList<OcrBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        try { return RecoverCore(blocks); }
        catch(OverflowException) { return null; }
        catch(FormatException) { return null; }
    }
    private static DiscountConfirmation? RecoverCore(IReadOnlyList<OcrBlock> blocks)
    {
        var candidates=blocks.Where(b=>OcrBlockValidator.IsValid(b)&&b.Confidence>=.45).ToArray();
        OcrBlock? Unique(string pattern,double minimum=.6)
        {
            var found=candidates.Where(b=>b.Confidence>=minimum&&Full(b,pattern)).ToArray();
            return found.Length==1?found[0]:null;
        }
        var header=Unique("ЦЕНА СО СКИДКОЙ"); if(header is null)return null;
        var hg=G(header); double hx=hg.XMin,hy=hg.YCenter,h=hg.Height;
        if(h<=0)return null;
        bool Near(OcrBlock b,double y,double tolerance=.55)=>Math.Abs(G(b).YCenter-y)<=h*tolerance;
        var headings=candidates.Where(b=>b.Confidence>=.6&&Near(b,hy)).ToArray();
        if(!headings.Any(b=>Full(b,"(?:ЦЕНА|ЕНА)")&&G(b).XMin<hx)||
           !headings.Any(b=>Full(b,"(?:КОЛ-ВО|КОL-80|КОL-ВО|КОЛ-80)")&&G(b).XMin>hx)||
           !headings.Any(b=>Label(b)=="ИТОГ"&&G(b).XMin>hx))return null;
        if(Unique("ПРИХОД",.45) is null||!candidates.Any(b=>b.Confidence>=.6&&ReceiptClassifier.Search(Label(b),@"^РН ККТ\b")))return null;
        if(candidates.Any(b=>ReceiptClassifier.Search(Label(b),"ВОЗВРАТ|ОТМЕНА|РАСХОД|ОТКАЗ|СПИСАН[ОЫ] БОНУС|ОПЛАТА БОНУС")))return null;
        var quantity=candidates.Where(b=>Full(b,@"1\s*(?:ШТ|WТ|LТ|ОТ|Т)\.?")&&hy+h*.8<G(b).YCenter&&G(b).YCenter<hy+h*2.2).ToArray();
        if(quantity.Length!=1)return null;
        var q=quantity[0];var qg=G(q);double qx=qg.XMin,qy=qg.YCenter;
        var money=candidates.Where(b=>b.Confidence>=.6&&Full(b,@"\d+[.,]\d{2}")).ToArray();
        var prices=money.Where(b=>Near(b,qy)).OrderBy(b=>G(b).XMin).ToArray();
        if(prices.Length!=3||!(G(prices[0]).XMin<hx&&hx<=G(prices[1]).XMin&&G(prices[1]).XMin<qx&&qx<G(prices[2]).XMin))return null;
        decimal before=Amount(prices[0]),price=Amount(prices[1]),total=Amount(prices[2]);
        if(!(before>price&&price>0&&price==total))return null;
        var names=candidates.Where(b=>b.Confidence>=.6&&hy+h*.3<G(b).YCenter&&G(b).YCenter<qy-h*.35&&G(b).XMin<hx&&ReceiptClassifier.Search(Label(b),"[А-ЯЁA-Z]{3,}")).ToArray();
        if(names.Length!=1)return null;
        string raw=names[0].Text;if(!ReceiptClassifier.Search(raw,@"^\d{3,8}\s+\S+"))return null;
        var gross=Unique(@"(?:ИТОГ|МТОГ|НТОГ)(?:О)?\s+[Б6]Е[З3]\s+СКИДОК");
        var discount=Unique("СКИДКА",.45);var payment=Unique("БЕЗНАЛИЧН?ЫМИ");
        var nets=candidates.Where(b=>b.Confidence>=.55&&Full(b,"(?:ИТОГ|МТОГ|МТОF|ИТОF)")&&G(b).YCenter>qy+h).ToArray();
        if(gross is null||discount is null||payment is null||nets.Length!=1)return null;
        var net=nets[0];double gy=G(gross).YCenter,dy=G(discount).YCenter,ny=G(net).YCenter,py=G(payment).YCenter;
        if(!(qy<gy&&gy<dy&&dy<ny&&ny<py))return null;
        OcrBlock? Linked(OcrBlock marker)
        {
            var g=G(marker);var options=money.Where(b=>G(b).XMin>g.XMax&&Near(b,g.YCenter,.48)).ToArray();
            return options.Length==1?options[0]:null;
        }
        var summary=new[]{Linked(gross),Linked(discount),Linked(net),Linked(payment)};
        if(summary.Any(b=>b is null)||summary.Distinct().Count()!=4)return null;
        decimal g0=Amount(summary[0]!),d=Amount(summary[1]!),n=Amount(summary[2]!),p=Amount(summary[3]!);
        if(g0!=before||d!=before-price||n<=0||p<=0)return null;
        var used=new HashSet<OcrBlock>(prices);foreach(var b in summary)used.Add(b!);
        var cards=candidates.Where(b=>qy<G(b).YCenter&&G(b).YCenter<gy&&Full(b,"СКИДКА ПО КАРТЕ(?: .+)?")).ToArray();
        if(cards.Length>0)
        {
            var card=Linked(cards[0]);if(cards.Length!=1||card is null||Amount(card)!=d||!used.Add(card))return null;
        }
        if(money.Any(b=>hy<G(b).YCenter&&G(b).YCenter<py+h*.45&&!used.Contains(b)))return null;
        if(candidates.Any(b=>!ReferenceEquals(b,q)&&qy+h*.4<G(b).YCenter&&G(b).YCenter<gy&&Full(b,@"\d+(?:[.,]\d+)?\s*(?:ШТ|WТ|LТ|ОТ|Т|КГ|KΓ)\.?")))return null;
        bool Compatible(decimal value)
        {
            string a=value.ToString("F2",CultureInfo.InvariantCulture),b=total.ToString("F2",CultureInfo.InvariantCulture);
            return a.Length==b.Length&&a.Zip(b).Count(c=>c.First!=c.Second)<=1;
        }
        if(!Compatible(n)||!Compatible(p)||(n==p&&n!=total))return null;
        if(candidates.Any(b=>!ReferenceEquals(b,payment)&&ReceiptClassifier.Search(Label(b),"^(?:НАЛИЧН|СДАЧА|БЕ[З3]НАЛИЧ)")))return null;
        var extra=new Dictionary<string,JsonElement>();
        void Add(string key,decimal value)=>extra.Add(key,JsonSerializer.SerializeToElement(PythonNumeric.FloatFromDecimal(value)));
        Add("price_before_discount",before);Add("discount",d);
        if(n!=total)Add("receipt_total_raw",n);if(p!=total)Add("payment_raw",p);
        // В Python удаляется только начальный артикул и пробельный разделитель.
        string name=ReceiptNameCorrector.FixName(Regex.Replace(raw,@"^\d+[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]+","",RegexOptions.CultureInvariant));
        return new DiscountConfirmation(new ReceiptItem{Name=name,NameRaw=raw,Quantity=1,Price=PythonNumeric.FloatFromDecimal(price),Total=PythonNumeric.FloatFromDecimal(total),AdditionalFields=extra},net.Text);
    }

    internal static IReadOnlyList<ReceiptItem> ParseDiscountProducts(IReadOnlyList<OcrRow> rows)
    {
        var confirmed=rows.SelectMany(r=>r.Blocks).Where(b=>b.DiscountConfirmation is not null).Select(b=>b.DiscountConfirmation!).ToArray();
        if(confirmed.Length!=1)return [];
        var i=confirmed[0].Item;
        return [new ReceiptItem{Name=i.Name,NameRaw=i.NameRaw,Quantity=i.Quantity,Price=i.Price,Total=i.Total,
            AdditionalFields=i.AdditionalFields is null?null:new Dictionary<string,JsonElement>(i.AdditionalFields)}];
    }
}
