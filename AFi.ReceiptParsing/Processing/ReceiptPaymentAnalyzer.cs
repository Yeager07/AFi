using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Извлечение платежей; не является подтверждением успешности операции.</summary>
internal static class ReceiptPaymentAnalyzer
{
    private const string PaymentLabel = @"(?:ОПЛАТА\s*:\s*)?(БЕЗНАЛИЧН[ЫИ]МИ|НАЛИЧН[ЫИ]МИ)\s*[:=.* ]*";
    private const string SignedAmount = @"([−–-]?\s*\d+[.,]\d{2})";
    private const string ProductPayment = @"(?:ОПЛАТА|СГЛАТА)\s*:\s*БЕЗНАЛИЧН[ЫИ]МИ(?:\s|[.*:])*(\d+[.,]\d{2})\s*";
    private static string[] Lines(IReadOnlyList<OcrRow> rows) => rows.Select(ReceiptClassifier.RowText).ToArray();
    private static string Header(string s) => TextNormalizer.NormalizeHeader(s);
    private static double FloatAmount(string s) => PythonNumeric.ParseFloat(string.Concat(s.Where(c=>!PythonUnicode.IsSpace(c))).Replace(',','.'));

    internal static double? PaymentAmount(string text)
    {
        var value=ReceiptClassifier.Trim(TextNormalizer.NormalizeOcr(text));
        value=Regex.Replace(value,@"(?<=\d)[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]*[PР]\.?$"," Р",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        var m=ReceiptClassifier.Full(value,@"\s*(\d+(?:[ \u00a0\u202f]\d{3})*[.,]\d{2})\s*(?:RUB|РУБ\.?|Р\.?|₽)?\s*",true);
        if(!m.Success) return null;
        double amount=FloatAmount(m.Groups[1].Value);
        return amount>0&&double.IsFinite(amount)?amount:null;
    }

    internal static (double? Amount,string? Line) FindPaymentTotal(IReadOnlyList<OcrRow> rows,ReceiptType type)
    {
        var lines=Lines(rows);
        string label=type==ReceiptType.Transfer?@"СУММА\s+ПЕРЕВОДА\s*[:=]?\s*(.*)":@"СУММА\s*[:=]?\s*(.*)";
        var candidates=new List<(double Amount,string Line)>();
        for(int i=0;i<lines.Length;i++)
        {
            var m=ReceiptClassifier.Full(Header(lines[i]),label);
            if(!m.Success) continue;
            // Python использует индекс в нормализованной строке для исходного хвоста.
            int cp=PythonUnicode.CodePoints(Header(lines[i])[..m.Groups[1].Index]).Length;
            var raw=lines[i]; int offset=0;
            for(int k=0;k<cp&&offset<raw.Length;k++) offset+=char.IsSurrogatePair(raw,offset)?2:1;
            string tail=ReceiptClassifier.Trim(raw[offset..]);
            if(tail.Length>0)
            {
                if(PaymentAmount(tail) is double amount) candidates.Add((amount,raw));
                continue;
            }
            foreach(int delta in type==ReceiptType.Transfer?new[]{1}:new[]{-1,1})
            {
                int j=i+delta;
                if(j<0||j>=lines.Length) continue;
                if(PaymentAmount(lines[j]) is not double amount) continue;
                if(j>0&&Header(lines[j-1]).Contains("КОМИССИЯ",StringComparison.Ordinal)) continue;
                candidates.Add((amount,raw));
            }
        }
        if(candidates.Count==0||candidates.Select(c=>c.Amount).Distinct().Count()!=1) return (null,null);
        return candidates[0];
    }

    internal static (double? Amount,string? Line,int? RowIndex) ConfirmedProductPayment(IReadOnlyList<OcrRow> rows)
    {
        var lines=Lines(rows);
        if(lines.Any(s=>ReceiptClassifier.Search(Header(s),@"(?<!БЕЗ)\bНАЛИЧН(?:ЫМИ|ЫЕ)\b"))) return (null,null,null);
        var payments=lines.Select((s,i)=>(Index:i,Match:ReceiptClassifier.Full(Header(s),ProductPayment))).Where(x=>x.Match.Success).ToArray();
        if(payments.Length!=1) return (null,null,null);
        var p=payments[0]; double amount=FloatAmount(p.Match.Groups[1].Value);
        if(amount<=0||!double.IsFinite(amount)) return (null,null,null);
        for(int j=p.Index-1;j>Math.Max(-1,p.Index-5);j--)
        {
            var m=ReceiptClassifier.Full(lines[j],@"\s*[.*:]*\s*(\d+[.,]\d{2})\s*");
            if(m.Success&&FloatAmount(m.Groups[1].Value)==amount&&lines.Skip(j+1).Take(p.Index-j-1).Any(s=>Header(s).Contains("НАЛОГИ",StringComparison.Ordinal)))
                return (amount,lines[p.Index],j);
        }
        return (null,null,null);
    }

    internal static bool RetailPaymentConflict(IReadOnlyList<OcrRow> rows,double total,Func<IReadOnlyList<OcrRow>,bool> confirmPriceFirst)
    {
        ArgumentNullException.ThrowIfNull(confirmPriceFirst);
        if(!double.IsFinite(total)) return true;
        try
        {
            var cash=new List<decimal>(); var cashless=new List<decimal>(); var lines=Lines(rows);
            for(int i=0;i<lines.Length;i++)
            {
                string normalized=Header(lines[i]);
                var m=ReceiptClassifier.Full(normalized,PaymentLabel+SignedAmount);
                if(!m.Success&&i+1<lines.Length&&ReceiptClassifier.Full(normalized,PaymentLabel).Success)
                    m=ReceiptClassifier.Full(normalized+" "+lines[i+1],PaymentLabel+SignedAmount);
                if(!m.Success) continue;
                string token=m.Groups[2].Value;
                decimal amount=ReceiptAmounts.ParseExactAmount(token);
                if(amount<0&&token.Contains('-')&&confirmPriceFirst(rows)) amount=-amount;
                (m.Groups[1].Value.StartsWith("БЕЗ",StringComparison.Ordinal)?cashless:cash).Add(amount);
            }
            var amounts=cash.Concat(cashless).ToArray();
            return amounts.Length>0&&(cash.Count>1||cashless.Count>1||amounts.Min()<0||PythonNumeric.SumDecimal(amounts)!=PythonNumeric.DecimalFromFloat(total));
        }
        catch(OverflowException){return true;}
        catch(FormatException){return true;}
    }

    internal static bool FallbackFinanciallyConfirmed(IReadOnlyList<OcrRow> rows,double total,Func<IReadOnlyList<OcrRow>,bool> confirmPriceFirst) =>
        double.IsFinite(total)&&total>0&&!RetailPaymentConflict(rows,total,confirmPriceFirst);

    internal static bool HasRejectedOperation(IReadOnlyList<OcrRow> rows,ReceiptType type)
    {
        var lines=Lines(rows).Select(Header).ToArray();
        if(type is ReceiptType.Transfer or ReceiptType.Terminal or ReceiptType.Tickets or ReceiptType.Form)
            if(lines.Any(s=>ReceiptClassifier.Search(s,@"\b(?:НЕ\s+ОДОБРЕНО|ОТКАЗ\w*|ОТКЛОН\w*|ОТМЕН\w*|ВОЗВРАТ\w*|НЕ\s+ВЫПОЛНЕН\w*)\b"))) return true;
        if(lines.Any(s=>ReceiptClassifier.Full(s,@"(?:КАССОВЫЙ ЧЕК\s*[/ :]*\s*)?ВОЗВРАТ ПРИХОДА[.:]?").Success||ReceiptClassifier.Full(s,@"(?:НЕ ОДОБРЕНО|ОТКЛОНЕНО|ОТКАЗ В ОПЛАТЕ|ОПЕРАЦИЯ ОТМЕНЕНА)[.:]?").Success)) return true;
        if(type!=ReceiptType.Form) return false;
        var head=lines.TakeWhile(s=>s!="ТОВАРЫ").ToArray();
        if(head.Any(s=>ReceiptClassifier.Search(s,@"\bНЕ\s*ОПЛАЧ(?:Е)?Н\b"))) return true;
        for(int i=0;i+1<head.Length;i++) if(head[i]=="НЕ"&&(head[i+1] is "ОПЛАЧЕН" or "ОПЛАЧН")) return true;
        return !head.Any(s=>ReceiptClassifier.Full(s,@"(?:СОСТОЯНИЕ\s*:?\s*)?ОПЛАЧ(?:Е)?Н").Success||ReceiptClassifier.Search(s,@"\sОПЛАЧ(?:Е)?Н$"));
    }
}
