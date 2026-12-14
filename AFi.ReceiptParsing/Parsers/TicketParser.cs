using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Билеты: стандартный, многострочный и транспортный форматы.</summary>
internal static class TicketParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private static Regex Rx(string p)=>new(p.Replace(@"\s",Space),RegexOptions.CultureInvariant);
    private static readonly Regex TicketLine=Rx(@"^\s*(\d+)\.\s+(.+)$"), Numbers=Rx(@"\d+\.\d+"), Name=Rx(@"^(.+?)\s+\d");
    internal static IReadOnlyList<ReceiptItem> ParseTickets(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var items=new List<ReceiptItem>();
        foreach(var row in rows)
        {
            var match=TicketLine.Match(TextNormalizer.NormalizeOcr(string.Join(" ",row.Blocks.Select(b=>b.Text))));
            if(!match.Success)continue;
            string rest=match.Groups[2].Value;
            var nums=Numbers.Matches(rest).Select(m=>m.Value).ToArray();
            if(nums.Length<2)continue;
            double price,qty,total;
            try
            {
                price=PythonNumeric.ParseFloat(nums[nums.Length>=3?nums.Length-3:nums.Length-2]);
                qty=nums.Length>=3?PythonNumeric.ParseFloat(nums[^2]):1;
                total=PythonNumeric.ParseFloat(nums[^1]);
            }
            catch(FormatException){continue;}catch(OverflowException){continue;}
            if(!double.IsFinite(price)||!double.IsFinite(qty)||!double.IsFinite(total))return [];
            var nm=Name.Match(rest);if(!nm.Success)continue;
            string name=TextNormalizer.CleanEdges(nm.Groups[1].Value);if(name.Length<2)continue;
            items.Add(new ReceiptItem{Name=ReceiptNameCorrector.FixName(name),NameRaw=name,Quantity=qty,Price=price,Total=total});
        }
        return items;
    }
    internal static IReadOnlyList<ReceiptItem> ParseTransportTicket(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        try{return TransportCore(rows);}catch(OverflowException){return [];}catch(FormatException){return [];}
    }
    private static IReadOnlyList<ReceiptItem> TransportCore(IReadOnlyList<OcrRow> rows)
    {
        if(ReceiptClassifier.Classify(rows)!=ReceiptType.Tickets)return [];
        var raw=rows.Select(ReceiptClassifier.RowText).ToArray();var lines=raw.Select(TextNormalizer.NormalizeHeader).ToArray();
        if(lines.Any(x=>ReceiptClassifier.Search(x,@"\b(?:НЕ\s+ОДОБРЕНО|ОТКАЗ\w*|ОТКЛОН\w*|ОТМЕН\w*|ВОЗВРАТ\w*|НЕ\s+ВЫПОЛНЕН\w*)\b")))return [];
        int[] Indices(string label)=>Enumerable.Range(0,lines.Length).Where(i=>lines[i]==label).ToArray();
        (int Index,Match Match)[] Matches(string p)=>lines.Select((s,i)=>(Index:i,Match:ReceiptClassifier.Full(s,p))).Where(x=>x.Match.Success).ToArray();
        var names=Indices("БИЛЕТ НА АВТОБУС");var fiscal=Indices("КАССОВЫЙ ЧЕК/ПРИХОД");
        var tariffs=Matches(@"СТОИМОСТЬ ПО ТАРИФУ\s*[:=]?\s*(\d+(?:[.,]\d{2})?)");
        var calcs=Matches(@"(\d+)\s*[XХ×*]\s*(\d+[.,]\d{2})");var paid=Matches(@"ПОЛУЧЕНО\s*:\s*(\d+[.,]\d{2})");
        if(names.Length!=1||fiscal.Length!=1||tariffs.Length!=1||calcs.Length!=1||paid.Length!=1)return [];
        var (ti,tm)=tariffs[0];var (ci,cm)=calcs[0];var (pi,pm)=paid[0];
        if(!(names[0]<ti&&ti<fiscal[0]&&fiscal[0]<ci&&ci<pi)||ci+1>=pi)return [];
        if(!ReceiptClassifier.Search(lines[ci-1],@"Б[ИHН]ЛЕТ.*ПАССАЖИРСК"))return [];
        decimal Money(string s)=>PythonNumeric.ParseDecimal(s.Replace(',','.'));
        decimal qty=Money(cm.Groups[1].Value),price=Money(cm.Groups[2].Value),tariff=Money(tm.Groups[1].Value),payment=Money(pm.Groups[1].Value);
        var amount=ReceiptPaymentAnalyzer.PaymentAmount(raw[ci+1]);
        var total=ReceiptTotalResolver.FindTotal(rows,ProductParsingPipeline.ConfirmPriceFirst,InlineTaxProductParser.ConfirmInlineTax).Amount;
        if(qty<=0||qty>100||price<=0||tariff!=price||amount is null||total is null||qty*price!=PythonNumeric.DecimalFromFloat(amount.Value)||qty*price!=payment||payment!=PythonNumeric.DecimalFromFloat(total.Value))return [];
        return [new ReceiptItem{Name="Билет на автобус",NameRaw=raw[names[0]],Quantity=PythonNumeric.FloatFromDecimal(qty),Price=PythonNumeric.FloatFromDecimal(price),Total=amount.Value}];
    }
    // Предварительные позиции до финансовой проверки и агрегации (9.9).
    internal static IReadOnlyList<ReceiptItem> ParseTicketCandidates(IReadOnlyList<OcrRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if(ReceiptClassifier.Classify(rows)!=ReceiptType.Tickets||ReceiptPaymentAnalyzer.HasRejectedOperation(rows,ReceiptType.Tickets))return [];
        var items=ParseTickets(rows);if(items.Count>0)return items;
        items=MultilineTicketParser.Parse(rows);if(items.Count>0)return items;
        return ParseTransportTicket(rows);
    }
}
