using System.Text.Json;
using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Товарная зона и восстановление стоимости по подтверждённой оплате.</summary>
internal static class ProductTableParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Pattern(string p)=>new(p.Replace(@"\s",Space),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly Regex Prices=Pattern(@"(\d+\.\d{1,2})(?![.,\d])(?!\s*(?:КГ|KГ|KΓ|KG|ГР|Г|G|МЛ|ML|Л|L)(?![\w]))");
    private static readonly Regex Quantity=Pattern(@"(?<![\w.,])(?<num>[0-9ОOоo]+(?:[.,][0-9ОOоoВBвb]+)?)\s*(?<unit>О?Ш[ТTГ]|[WwVv][TtRrГгFf]|[UuИи][TtТт]|[TtТт]|КГ|KГ|KΓ|KG|KX|КХ|KХ|КX|ГР|Г|G)\.?(?<mult>\s*[XХ×*](?![\w])|(?=$|\s|[.,;:]))");
    private static readonly Regex PureVat=Pattern(@"^\s*(?:[НH][АA][СCсc]|[НH][Дд][СCcс])\s*\d+\s*[%]?\.?\s*$");
    private static readonly Regex QuantityVat=Pattern(@"^(?:HDC|НДС)\s*(?:10|20|22)[XХ%]\s+");
    private static readonly string[] EndMarkers=["ИТОГ","ИТОГО","МТОГ","НТОГ","К ОПЛАТЕ","БЕЗНАЛ","НАЛИЧ","ПОЛУЧЕНО","СДАЧА","СУММА(РУБ)","СУММА РУБ","CYMMA РУБ","КАССИР","СНО:","ФП:","ФД:","ФН:"];
    private static bool IsEnd(string upper)=>EndMarkers.Any(m=>upper.Contains(m,StringComparison.Ordinal));
    private static string Raw(OcrRow row)=>string.Join(" ",row.Blocks.Select(b=>b.Text));
    private static double Y(OcrBlock b)=>PythonNumeric.SumCompensated(b.BoundingBox.Select(p=>p.Y))/4;
    private static double X(OcrBlock b)=>MergedRowSplitter.X(b);
    private static bool HasGeometry(OcrBlock b)=>b.BoundingBox is {Length:4};

    internal static (string Text,double Quantity,string[] Tokens)? FindMultilineCandidate(OcrRow row,OcrRow next)
    {
        if(row.Blocks.Count!=2||next.Blocks.Count!=2)return null;
        var all=row.Blocks.Concat(next.Blocks).ToArray();
        if(!all.All(HasGeometry))return null;
        var name=row.Blocks[0];var qty=row.Blocks[1];
        string qtyText=QuantityVat.Replace(ReceiptClassifier.Trim(qty.Text),"",1);
        var match=Quantity.Match(ReceiptClassifier.Trim(TextNormalizer.NormalizeOcr(qtyText)));
        string normalizedQty=ReceiptClassifier.Trim(TextNormalizer.NormalizeOcr(qtyText));
        if(!match.Success||match.Index!=0||match.Length!=normalizedQty.Length||match.Groups["mult"].Length==0)return null;
        string text=TextNormalizer.NormalizeOcr(name.Text),upper=TextNormalizer.NormalizeHeader(text);
        if(Regex.Matches(text,@"[А-Яа-яЁё]").Count<5||ProductRowParser.ShouldSkipRow(upper)||TotalMarkerRecovery.IsProductZoneHeader(text)||IsEnd(upper)||Prices.IsMatch(text))return null;
        if(X(name)>=X(qty))return null;
        double h=all.Max(b=>OcrGeometry.GetBounds(b).Height);
        double dy=next.Blocks.Min(Y)-row.Blocks.Max(Y);
        if(!(dy>0&&dy<=2*h)||Math.Abs(Y(next.Blocks[0])-Y(next.Blocks[1]))>h||X(next.Blocks[0])>=X(next.Blocks[1]))return null;
        var parsed=PurchaseQuantityParser.Parse(TextNormalizer.NormalizeOcr(qtyText));
        if(parsed.Match is null)return null;
        return (text+" "+qtyText,parsed.Quantity,next.Blocks.Select(b=>ReceiptClassifier.Trim(b.Text)).ToArray());
    }

    internal static ReceiptItem? RecoverMultilineProduct(OcrRow row,OcrRow next)
    {
        var candidate=FindMultilineCandidate(row,next);
        if(candidate is null)return null;
        var (text,quantity,tokens)=candidate.Value;
        if(!tokens.All(t=>ReceiptClassifier.Full(t,@"\d+\.\d{2}").Success))return null;
        try
        {
            decimal price=PythonNumeric.ParseDecimal(tokens[0]),total=PythonNumeric.ParseDecimal(tokens[1]);
            if(price<=0||Math.Abs(PythonNumeric.DecimalFromFloat(quantity)*price-total)>.01m)return null;
            var item=ProductRowParser.ParseProductRow(text+" "+string.Join(" ",tokens));
            return item is not null&&item.Name!="Товар"?item:null;
        }
        catch(OverflowException){return null;}
        catch(FormatException){return null;}
    }

    internal static IReadOnlyList<ReceiptItem> ParseProducts(IReadOnlyList<OcrRow> rows,
        Func<IReadOnlyList<OcrRow>,decimal,bool> confirmPriceFirst,
        Func<IReadOnlyList<OcrRow>,bool> confirmInlineTax)
    {
        ArgumentNullException.ThrowIfNull(rows);ArgumentNullException.ThrowIfNull(confirmPriceFirst);ArgumentNullException.ThrowIfNull(confirmInlineTax);
        var items=new List<ReceiptItem>();bool inZone=false,allExplicit=true;string? lastName=null;
        var payment=ReceiptPaymentAnalyzer.ConfirmedProductPayment(rows);
        double? paymentTotal=payment.Amount;int? boundary=payment.RowIndex;
        if(paymentTotal.HasValue&&ReceiptTotalResolver.FindTotal(rows,confirmPriceFirst,confirmInlineTax).Amount!=paymentTotal)
        {paymentTotal=null;boundary=null;}
        var consumed=new HashSet<int>();
        for(int i=0;i<rows.Count;i++)
        {
            if(consumed.Contains(i))continue;
            if(i==boundary)break;
            string text=Raw(rows[i]),upper=TextNormalizer.NormalizeHeader(text);
            if(!inZone){if(TotalMarkerRecovery.IsProductZoneHeader(text))inZone=true;continue;}
            if(IsEnd(upper))break;
            if(i+1<rows.Count&&i+1!=boundary)
            {
                var merged=RecoverMultilineProduct(rows[i],rows[i+1]);
                if(merged is not null){items.Add(merged);consumed.Add(i+1);lastName=null;continue;}
            }
            var item=ProductRowParser.ParseProductRow(text,lastName);
            if(item is not null)
            {
                string normalized=TextNormalizer.NormalizeOcr(text);
                if(PurchaseQuantityParser.Parse(normalized).Match is null||Quantity.Matches(normalized).Count(m=>m.Groups["mult"].Length>0)>1)allExplicit=false;
                items.Add(item);lastName=null;
            }
            else if(Regex.Matches(text,@"[А-Яа-яA-Za-z]").Count>=3&&!Prices.IsMatch(TextNormalizer.NormalizeOcr(text))&&!ProductRowParser.ShouldSkipRow(upper)&&!PureVat.IsMatch(text))
                lastName=TextNormalizer.CleanEdges(text);
        }
        // Никакой подгонки по разнице с итогом. Только подтверждённая сумма всех произведений.
        if(items.Count>0&&allExplicit&&paymentTotal.HasValue)
        {
            try
            {
                var calculated=items.Select(i=>PythonNumeric.MultiplyAndQuantizeCents(PythonNumeric.DecimalFromFloat(i.Quantity),PythonNumeric.DecimalFromFloat(i.Price))).ToArray();
                if(items.All(i=>i.Price>0)&&PythonNumeric.SumDecimal(calculated)==PythonNumeric.DecimalFromFloat(paymentTotal.Value))
                {
                    var corrected=items.ToArray();
                    for(int i=0;i<items.Count;i++)
                    {
                        var old=items[i];
                        if(Math.Abs(PythonNumeric.DecimalFromFloat(old.Total)-calculated[i])<=.01m)continue;
                        var extra=old.AdditionalFields is null?new Dictionary<string,JsonElement>():new Dictionary<string,JsonElement>(old.AdditionalFields);
                        extra["total_raw"]=JsonSerializer.SerializeToElement(old.Total);
                        corrected[i]=new ReceiptItem{Name=old.Name,NameRaw=old.NameRaw,Quantity=old.Quantity,Price=old.Price,Total=PythonNumeric.FloatFromDecimal(calculated[i]),AdditionalFields=extra};
                    }
                    return corrected;
                }
            }
            catch(OverflowException){/* Не подтверждаем исправление за пределами decimal. */}
            catch(FormatException){/* Сохраняем исходные стоимости для последующей проверки. */}
        }
        return items;
    }
}
