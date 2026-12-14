using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

internal static class TotalRowRecovery
{
    private static readonly string[] Markers=["ИТОГ","ИТОГО","МТОГ","НТОГ","К ОПЛАТЕ"];
    private static readonly string[] Exclude=["НДС","HAC","СУММА(РУБ)","СУММА РУБ","CYMMA РУБ","БЕЗНАЛ","НАЛИЧ","ПОЛУЧЕНО","СДАЧА","ОПЛАТА:","ОПЛАТА ","БЕЗ СКИД","6ЕЗ СКИД","БЕ3 СКИД","6Е3 СКИД","ДО СКИД"];
    internal static bool RowHasMarker(string text,IReadOnlyList<string> markers,IReadOnlyList<string>? exclude=null)
    {
        string upper=TextNormalizer.NormalizeHeader(TextNormalizer.NormalizeOcr(text));
        return !(exclude?.Any(s=>upper.Contains(s,StringComparison.Ordinal))??false)&&markers.Any(s=>upper.Contains(s,StringComparison.Ordinal));
    }
    internal static bool IsTotalRow(string text)
    {
        if(TextNormalizer.NormalizeHeader(text).Contains("ЦЕНА СО СКИДКОЙ",StringComparison.Ordinal)&&!ReceiptClassifier.Search(text,@"\d+[.,]\d{2}"))return false;
        return !ReceiptClassifier.IsAuxiliaryTotal(text)&&RowHasMarker(text,Markers,Exclude);
    }
    // Fallback из find_total: вызывается только при отсутствии обычного итога.
    internal static (double? Amount,string? Line) RecoverTaxMergedTotal(IReadOnlyList<OcrRow> rows)
    {
        static string Raw(OcrRow r)=>string.Join(" ",r.Blocks.Select(b=>b.Text));
        var payments=new HashSet<double>();
        foreach(var row in rows)
        {
            string line=Raw(row);
            if(ReceiptClassifier.Full(ReceiptClassifier.Trim(TextNormalizer.NormalizeHeader(line)),@"ОПЛАТА\s*:\s*БЕЗНАЛИЧН[ЫИ]МИ(?:\s|[.*:])*\d+[.,]\d{2}").Success)
                payments.UnionWith(ReceiptAmounts.ExtractPrices(line));
        }
        foreach(var row in rows)
        {
            string line=Raw(row);
            if(!row.Blocks.Any(b=>ReceiptClassifier.Full(ReceiptClassifier.Trim(TextNormalizer.NormalizeHeader(b.Text)),@"ИТОГ(?:О)?(?:\s|[:.,])*").Success)||!TextNormalizer.NormalizeHeader(line).Contains("НАЛОГИ",StringComparison.Ordinal))continue;
            var amounts=ReceiptAmounts.ExtractPrices(line).Where(payments.Contains).Distinct().ToArray();
            if(amounts.Length==1)return (amounts[0],line);
        }
        return (null,null);
    }
}
