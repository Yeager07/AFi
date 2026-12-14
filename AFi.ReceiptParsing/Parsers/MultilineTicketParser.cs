using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Многострочные билеты: зависимость классификатора из стабильного Python.</summary>
internal static class MultilineTicketParser
{
    private const string NamePattern = @"\s*(?:\d+\.\s*)?БИЛЕТ\s*";
    private const string CalculationPattern = @"\s*(\d+(?:[.,]\d{1,3})?)\s*[XХ×*]\s*(\d+[.,]\d{2})\s+[=≡]?\s*(\d+[.,]\d{2})\s*(?:RUB|[РP][УY][БB6EЕ]|[РP]|₽)?\.?\s*";

    internal static IReadOnlyList<ReceiptItem> Parse(IReadOnlyList<OcrRow> rows)
    {
        var items=new List<ReceiptItem>();
        bool pendingName=false, awaitingFirstCalc=false;
        foreach(var row in rows)
        {
            var text=ReceiptClassifier.RowText(row);
            if(ReceiptClassifier.Full(TextNormalizer.NormalizeHeader(text),NamePattern,true).Success)
            {
                if(awaitingFirstCalc) return [];
                pendingName=true; awaitingFirstCalc=true; continue;
            }
            if(!pendingName) continue;
            var match=ReceiptClassifier.Full(TextNormalizer.NormalizeOcr(text),CalculationPattern,true);
            if(!match.Success)
            {
                if(awaitingFirstCalc||ReceiptClassifier.Search(PythonUnicode.Upper(text),@"^\s*\d+(?:[.,]\d+)?\s*[XХ×*]")) return [];
                pendingName=false; continue;
            }
            double quantity,price,total;
            try
            {
                quantity=PythonNumeric.ParseFloat(match.Groups[1].Value.Replace(',','.'));
                price=PythonNumeric.ParseFloat(match.Groups[2].Value.Replace(',','.'));
                total=PythonNumeric.ParseFloat(match.Groups[3].Value.Replace(',','.'));
            }
            catch(FormatException) { return []; }
            catch(OverflowException) { return []; }
            // Неконечные числа не принимаются в финансовой позиции.
            if(!double.IsFinite(quantity)||!double.IsFinite(price)||!double.IsFinite(total)||
                quantity<=0||quantity!=Math.Truncate(quantity)||price<=0||total<=0||Math.Abs(quantity*price-total)>0.01+1e-8) return [];
            items.Add(new ReceiptItem{Name="Билет",NameRaw="Билет",Quantity=quantity,Price=price,Total=total});
            awaitingFirstCalc=false;
        }
        return awaitingFirstCalc?Array.Empty<ReceiptItem>():items;
    }
}
