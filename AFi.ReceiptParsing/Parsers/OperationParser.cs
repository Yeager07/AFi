using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Подтверждённые операции без товарной таблицы.</summary>
internal static class OperationParser
{
    private const string Reject = @"\b(?:НЕ\s+ОДОБРЕНО|ОТКАЗ\w*|ОТКЛОН\w*|ОТМЕН\w*|ВОЗВРАТ\w*|НЕ\s+ВЫПОЛНЕН\w*)\b";
    private static IReadOnlyList<ReceiptItem> CreateOperationItem(string name,string raw,double amount) =>
        [new ReceiptItem { Name=name, NameRaw=raw, Quantity=1, Price=amount, Total=amount }];

    private static bool Full(string s,string pattern)=>ReceiptClassifier.Full(s,pattern).Success;
    private static double? ConfirmAmount(IReadOnlyList<OcrRow> rows,ReceiptType type)
    {
        var amount=ReceiptPaymentAnalyzer.FindPaymentTotal(rows,type).Amount;
        if(amount is null||!double.IsFinite(amount.Value)||amount.Value<=0)return null;
        var total=ReceiptTotalResolver.FindTotal(rows,ProductParsingPipeline.ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax).Amount;
        return total==amount?amount:null;
    }

    internal static IReadOnlyList<ReceiptItem> ParseTerminalPayment(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try
        {
            if(ReceiptClassifier.Classify(rows)!=ReceiptType.Terminal||!ReceiptClassifier.IsTerminalReceipt(rows))return [];
            var raw=rows.Select(ReceiptClassifier.RowText).ToArray();
            var lines=raw.Select(TextNormalizer.NormalizeHeader).ToArray();
            if(lines.Any(x=>ReceiptClassifier.Search(x,Reject)))return [];
            var labels=lines.Count(x=>Full(x,@"СУММА\s*[:=]?\s*(.*)"));
            var approved=Enumerable.Range(0,lines.Length).Where(i=>Full(lines[i],@"ОДОБРЕНО\s*[:.!]?")).ToArray();
            var operations=Enumerable.Range(0,lines.Length).Where(i=>Full(lines[i],@"ОПЛАТА\s*[:.]?")).ToArray();
            if(labels!=1||approved.Length!=1||operations.Length!=1||operations[0]>=approved[0])return [];
            var amount=ConfirmAmount(rows,ReceiptType.Terminal);
            return amount is null?[]:CreateOperationItem("Оплата через терминал",raw[operations[0]],amount.Value);
        }
        catch(OverflowException){return [];}catch(FormatException){return [];}
    }

    internal static IReadOnlyList<ReceiptItem> ParseBankTransfer(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try
        {
            if(ReceiptClassifier.Classify(rows)!=ReceiptType.Transfer)return [];
            var raw=rows.Select(ReceiptClassifier.RowText).ToArray();
            var lines=raw.Select(TextNormalizer.NormalizeHeader).ToArray();
            if(lines.Any(x=>ReceiptClassifier.Search(x,Reject)))return [];
            var names=Enumerable.Range(0,lines.Length).Where(i=>lines[i]=="ПЕРЕВОД ПО СБП").ToArray();
            var labels=Enumerable.Range(0,lines.Length).Where(i=>Full(lines[i],@"СУММА\s+ПЕРЕВОДА\s*[:=]?\s*(.*)")).ToArray();
            if(names.Length!=1||labels.Length!=1||names[0]>=labels[0]||!lines.Contains("ЧЕК ПО ОПЕРАЦИИ"))return [];
            if(!lines.Any(x=>x.StartsWith("НОМЕР ОПЕРАЦИИ В СБП",StringComparison.Ordinal)))return [];
            var amount=ConfirmAmount(rows,ReceiptType.Transfer);
            return amount is null?[]:CreateOperationItem("Перевод по СБП",raw[names[0]],amount.Value);
        }
        catch(OverflowException){return [];}catch(FormatException){return [];}
    }
}
