using System.Text.RegularExpressions;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Количество покупки по правилам стабильного Python-парсера.</summary>
internal static class PurchaseQuantityParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private const string Pattern = @"(?<![\w.,])(?<num>[0-9ОOоo]+(?:[.,][0-9ОOоoВBвb]+)?)\s*(?<unit>О?Ш[ТTГ]|[WwVv][TtRrГгFf]|[UuИи][TtТт]|[TtТт]|КГ|KГ|KΓ|KG|KX|КХ|KХ|КX|ГР|Г|G)\.?(?<mult>\s*[XХ×*](?![\w])|(?=$|\s|[.,;:]))";
    private static readonly Regex QuantityPattern = new(Pattern.Replace(@"\s",Space),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly HashSet<string> WeightUnits = new(StringComparer.Ordinal){"КГ","KГ","KΓ","KG","KX","КХ","KХ","КX","ГР","Г","G"};
    private static readonly HashSet<string> AmbiguousUnits = new(StringComparer.Ordinal){"KX","КХ","KХ","КX"};

    // Финансовая проверка использует и совпадения, отбрасываемые Parse.
    internal static MatchCollection RawMatches(string row) => QuantityPattern.Matches(row);

    internal static string NormalizeQuantityToken(string raw) =>
        string.Concat(raw.Select(c=>c is 'О' or 'O' or 'о' or 'o'?'0':c is 'В' or 'B' or 'в' or 'b'?'8':c)).Replace(',','.');

    // Match сохраняется для последующего удаления расчётной части из названия.
    internal static (Match? Match,double Quantity) Parse(string row)
    {
        ArgumentNullException.ThrowIfNull(row);
        Match? best=null; double bestQuantity=1;
        foreach(Match match in RawMatches(row))
        {
            string raw=match.Groups["num"].Value;
            string num=NormalizeQuantityToken(raw);
            double quantity=PythonNumeric.ParseFloat(num);
            string unit=match.Groups["unit"].Value.ToUpperInvariant();
            bool weight=WeightUnits.Contains(unit), mult=match.Groups["mult"].Length>0;
            if(!double.IsFinite(quantity)||quantity<=0)continue;
            if(weight&&!mult&&!num.Contains('.'))continue;
            if(AmbiguousUnits.Contains(unit)||raw.Any(c=>c is 'В' or 'B' or 'в' or 'b')||(weight&&!mult))
            {
                var prices=ReceiptAmounts.ExtractPrices(row[..match.Index]+" "+row[(match.Index+match.Length)..]);
                if(prices.Count<2||Math.Abs(quantity*prices[^2]-prices[^1])>.02)continue;
            }
            if((unit is "T" or "Т")&&!mult)continue;
            if(!weight&&quantity!=Math.Truncate(quantity))continue;
            if(best is null||mult||best.Groups["mult"].Length==0)
            {
                best=match;bestQuantity=quantity;
            }
        }
        return (best,bestQuantity);
    }

    internal static (bool Found,double Quantity) PurchaseQuantity(string row)
    {
        var result=Parse(row);return(result.Match is not null,result.Quantity);
    }
}
