using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Обязательные зависимости полного group_into_rows. Не подключается к AFi до их переноса.</summary>
internal sealed record RowPreparationDependencies(
    Func<string,ReceiptItem?> ParseProductRow,
    Func<string,(bool Found,double Quantity)> PurchaseQuantity,
    Func<string,IReadOnlyList<double>> ExtractPrices,
    Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>> ParseProducts,
    Func<IReadOnlyList<OcrRow>,IReadOnlyList<OcrBlock>,IReadOnlyList<ReceiptItem>> RecoverStandardTable,
    Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>> ParseMultilinePurchase,
    Func<IReadOnlyList<OcrRow>,ReceiptType> Classify,
    Func<IReadOnlyList<OcrBlock>,DiscountConfirmation?> RecoverDiscountTotal,
    Func<IReadOnlyList<OcrBlock>,IReadOnlyList<ReceiptItem>> RecoverOrderForm);

internal static class RowPreparationPipeline
{
    private static OcrBlock[] ValidateAndCopy(IEnumerable<OcrBlock?> blocks) => blocks.Where(OcrBlockValidator.IsValid)
        .Select(b=>new OcrBlock{Text=b!.Text,Confidence=b.Confidence,BoundingBox=(OcrPoint[])b.BoundingBox.Clone(),IntegerCoordinateMask=b.IntegerCoordinateMask}).ToArray();
    private static bool ValidThreshold(double t)=>double.IsFinite(t)&&t>=0&&t<=1_000_000_000;
    private static OcrBlock[] Weak(OcrBlock[] blocks)=>blocks.Where(b=>b.Confidence>=.5&&b.Confidence<.6).ToArray();
    private static IReadOnlyList<OcrRow> Prefix(OcrBlock[] blocks,OcrBlock[] weak,Func<string,ReceiptItem?> parseProductRow,double t)=>
        TableHeaderRecovery.RepairDiscountHeaderBlocks(MergedRowSplitter.SplitMergedProductRows(RowGrouper.GroupWithTotalRecovery(blocks,t),parseProductRow),weak);
    // Изолированный промежуточный этап для проверки до реализации остальных парсеров.
    internal static IReadOnlyList<OcrRow> PreparePrefix(IEnumerable<OcrBlock?>? blocks,Func<string,ReceiptItem?> parseProductRow,double yThreshold=15)
    {
        ArgumentNullException.ThrowIfNull(parseProductRow);
        if(blocks is null||!ValidThreshold(yThreshold)) return [];
        var valid=ValidateAndCopy(blocks); return Prefix(valid,Weak(valid),parseProductRow,yThreshold);
    }
    internal static IReadOnlyList<OcrRow> Prepare(IEnumerable<OcrBlock?>? blocks,RowPreparationDependencies d,double yThreshold=15)
    {
        ArgumentNullException.ThrowIfNull(d);
        ArgumentNullException.ThrowIfNull(d.ParseProductRow); ArgumentNullException.ThrowIfNull(d.PurchaseQuantity);
        ArgumentNullException.ThrowIfNull(d.ExtractPrices); ArgumentNullException.ThrowIfNull(d.ParseProducts);
        ArgumentNullException.ThrowIfNull(d.RecoverStandardTable); ArgumentNullException.ThrowIfNull(d.ParseMultilinePurchase);
        ArgumentNullException.ThrowIfNull(d.Classify); ArgumentNullException.ThrowIfNull(d.RecoverDiscountTotal); ArgumentNullException.ThrowIfNull(d.RecoverOrderForm);
        if(blocks is null||!ValidThreshold(yThreshold)) return [];
        var valid=ValidateAndCopy(blocks); if(valid.Length==0) return [];
        var weak=Weak(valid);
        IReadOnlyList<OcrRow> rows=Prefix(valid,weak,d.ParseProductRow,yThreshold);
        rows=WeakNameRecovery.RecoverWeakProductNames(rows,weak,d.PurchaseQuantity,d.ExtractPrices,d.ParseProducts);
        var header=TableHeaderRecovery.FindStandardTableHeader(rows,weak);
        if(header is not null&&d.ParseProducts(rows).Count==0&&d.RecoverStandardTable(rows,weak).Count>0)
        {
            var (index,block)=header.Value;
            var candidates=weak.Where(b=>ReferenceEquals(b,block)||(Regex.IsMatch(b.Text,@"[А-Яа-я]{4,}",RegexOptions.CultureInvariant)&&Regex.IsMatch(b.Text,@"(?:НДС|НАС|HAC)\s*\d{2}%?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))).Select(b=>b.CopyForProcessing()).ToArray();
            rows=ReplaceFirst(rows,index,b=>b.CopyForProcessing(weakTableCandidates:candidates));
        }
        rows=WeakNameRecovery.RecoverWeakPurchaseName(rows,weak,d.ParseMultilinePurchase);
        if(d.Classify(rows)==ReceiptType.Fastfood) rows=WeakNameRecovery.RecoverFastFoodNames(rows,valid);
        var confirmed=d.RecoverDiscountTotal(valid);
        if(confirmed is not null&&rows.Count>0) rows=ReplaceFirst(rows,0,b=>b.CopyForProcessing(discountConfirmation:confirmed));
        if(rows.Count>0&&d.Classify(rows)==ReceiptType.Form)
        {
            var items=d.RecoverOrderForm(valid);
            if(items.Count>0) rows=ReplaceFirst(rows,0,b=>b.CopyForProcessing(orderFormItems:items.ToArray()));
        }
        return rows;
    }
    private static IReadOnlyList<OcrRow> ReplaceFirst(IReadOnlyList<OcrRow> rows,int index,Func<OcrBlock,OcrBlock> replace)
    {
        var result=rows.ToArray(); var b=rows[index].Blocks;
        result[index]=new OcrRow{Blocks=new[]{replace(b[0])}.Concat(b.Skip(1)).ToArray()}; return result;
    }
}
