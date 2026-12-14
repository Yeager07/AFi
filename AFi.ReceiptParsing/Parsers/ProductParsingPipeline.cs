using System.Globalization;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Товарная ветвь до окончательной финансовой проверки и агрегации (9.9).</summary>
internal static class ProductParsingPipeline
{
    internal static bool ConfirmPriceFirst(IReadOnlyList<OcrRow> rows, decimal expected) =>
        PriceFirstProductParser.ConfirmPriceFirst(rows, expected, InlineTaxProductParser.ConfirmInlineTax);
    internal static IReadOnlyList<ReceiptItem> ParseTable(IReadOnlyList<OcrRow> rows) =>
        ProductTableParser.ParseProducts(rows, ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax);
    internal static IReadOnlyList<OcrRow> Prepare(IEnumerable<OcrBlock?>? blocks,
        Func<IReadOnlyList<OcrBlock>,IReadOnlyList<ReceiptItem>> recoverOrderForm, double yThreshold=15) =>
        RowPreparationPipeline.Prepare(blocks, new RowPreparationDependencies(
            s=>ProductRowParser.ParseProductRow(s), PurchaseQuantityParser.PurchaseQuantity,
            s=>ReceiptAmounts.ExtractPrices(s), ParseTable,
            (r,w)=>DamagedTableRecovery.RecoverStandardTable(r,w,ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax),
            SinglePurchaseParser.ParseMultilinePurchase, ReceiptClassifier.Classify,
            DiscountTotalRecovery.RecoverDiscountTotal, recoverOrderForm), yThreshold);

    // Не является публичным финансовым результатом: проверки и агрегация ещё не перенесены.
    internal static IReadOnlyList<ReceiptItem> ParseProductCandidates(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if(ReceiptClassifier.Classify(rows)!=ReceiptType.Products || ReceiptPaymentAnalyzer.HasRejectedOperation(rows,ReceiptType.Products))return [];
        var items=DiscountTotalRecovery.ParseDiscountProducts(rows);if(items.Count>0)return items;
        items=ParseTable(rows);if(items.Count>0)return items;
        var weak=rows.SelectMany(r=>r.Blocks).FirstOrDefault(b=>b.WeakTableCandidates is not null)?.WeakTableCandidates;
        if(weak is {Count:>0}){items=DamagedTableRecovery.RecoverStandardTable(rows,weak,ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax);if(items.Count>0)return items;}
        items=DamagedTableRecovery.RecoverDiscountTable(rows,ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax);if(items.Count>0)return items;
        items=PriceFirstProductParser.ParsePriceFirstProducts(rows,InlineTaxProductParser.ConfirmInlineTax);if(items.Count>0)return items;
        items=InlineTaxProductParser.ParseInlineTaxProducts(rows);if(items.Count>0)return items;
        items=InlineTaxProductParser.ParseTaxPriceFirstProducts(rows);if(items.Count>0)return items;
        var single=RecoverSingleMultilineName(rows);if(single is not null)return [single];
        items=SinglePurchaseParser.ParseMultilinePurchase(rows);if(items.Count>0)return items;
        return SinglePurchaseParser.ParseAdvancePayment(rows);
    }
    internal static ReceiptItem? RecoverSingleMultilineName(IReadOnlyList<OcrRow> rows)
    {
        try{return RecoverCore(rows);}catch(OverflowException){return null;}catch(FormatException){return null;}
    }
    private static ReceiptItem? RecoverCore(IReadOnlyList<OcrRow> rows)
    {
        var lines=rows.Select(r=>string.Join(" ",r.Blocks.Select(b=>b.Text))).ToArray();
        var upper=lines.Select(TextNormalizer.NormalizeHeader).ToArray();
        bool Full(string s,string p)=>ReceiptClassifier.Full(s,p).Success;
        if(!upper.Any(s=>ReceiptClassifier.Search(s,@"КАССОВ(?:ЫЙ|ИЙ) ЧЕК\b")))return null;
        var totals=Enumerable.Range(0,lines.Length).Where(i=>Full(upper[i],@"ИТОГ(?:О)?(?:\s|[:.,])*")).ToArray();
        if(totals.Length!=1)return null;
        int end=totals[0],start=-1;
        for(int i=0;i<end;i++)if(TotalMarkerRecovery.IsProductZoneHeader(lines[i]))start=i;
        if(start<0)return null;
        var zone=Enumerable.Range(start+1,end-start-1).Where(i=>!Full(ReceiptClassifier.Trim(upper[i]),@"(?:[ЦСЕ]ЕНА|ЕНА)\s+СТОИМОСТЬ|\[[A-ZА-Я0-9+]+\]\s*\d+")).Select(i=>rows[i]).ToArray();
        if(zone.Length!=2)return null;
        var candidate=ProductTableParser.FindMultilineCandidate(zone[0],zone[1]);
        if(candidate is null)return null;
        var (text,quantity,tokens)=candidate.Value;
        if(quantity!=1||tokens.Length!=2||!Full(tokens[0],@"\d+\.\d{2}")||!Full(tokens[1],@"[^\w\s.,]\d+\.\d{2}".Replace(@"\s",@"\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000")))return null;
        if(end+1>=lines.Length||!Full(lines[end+1],@"[. ]*\d+\.\d{2}"))return null;
        decimal total=PythonNumeric.ParseDecimal(lines[end+1].Trim('.',' '));
        if(total<=0||ReceiptTotalResolver.FindTotal(rows,ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax).Amount!=PythonNumeric.FloatFromDecimal(total))return null;
        string formatted=total.ToString("F2",CultureInfo.InvariantCulture);
        if(tokens.Any(t=>!t.EndsWith(formatted[1..],StringComparison.Ordinal)))return null;
        var payments=new List<decimal>();
        for(int i=end+2;i<Math.Min(lines.Length-1,end+7);i++)
            if(Full(ReceiptClassifier.Trim(upper[i]),@"(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИ-?\s*Ч?НЫМИ[. ]*")&&Full(lines[i+1],@"[. ]*\d+\.\d{2}"))payments.Add(PythonNumeric.ParseDecimal(lines[i+1].Trim('.',' ')));
        if(payments.Count!=1||payments[0]!=total)return null;
        var item=ProductRowParser.ParseProductRow(text+" "+formatted+" "+formatted);
        if(item is null||item.Name=="Товар")return null;
        var extra=item.AdditionalFields is null?new Dictionary<string,JsonElement>():new Dictionary<string,JsonElement>(item.AdditionalFields);
        extra["price_inferred"]=JsonSerializer.SerializeToElement(true);extra["ocr_price_tokens"]=JsonSerializer.SerializeToElement(tokens);
        return new ReceiptItem{Name=item.Name,NameRaw=item.NameRaw,Quantity=item.Quantity,Price=item.Price,Total=item.Total,AdditionalFields=extra};
    }
}
