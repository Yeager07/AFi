using System.Text.RegularExpressions;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;

namespace AFi.ReceiptParsing.Parsers;

/// <summary>Разбор одной товарной строки; итоговая финансовая проверка выполняется отдельно.</summary>
internal static class ProductRowParser
{
    private const string Space = @"[\u0009-\u000D\u001C-\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]";
    private const RegexOptions Options = RegexOptions.CultureInvariant;
    private static Regex Pattern(string p) => new(p.Replace(@"\s", Space), Options | RegexOptions.IgnoreCase);
    private static readonly Regex Prices = Pattern(@"(\d+\.\d{1,2})(?![.,\d])(?!\s*(?:КГ|KГ|KΓ|KG|ГР|Г|G|МЛ|ML|Л|L)(?![\w]))");
    private static readonly Regex Vat = Pattern(@"НДС\s*\d+[ОOо0]*\s*[%ЪъЬь]?\.?");
    private static readonly Regex VatFallback = Pattern(@"\b[НH][АA][СCсc]\s*\d+\s*[%]?|\bНДС\s*\d+\s*[%]?");
    private static readonly string[] SkipStarts = ["СКИДКА","CКИДКА","CKИДKA","БОНУС","БАЛАНС","ВКЛЮЧАЯ","СУММ","СУМН","CYMM","CУM","СУМА","КОМИССИЯ"];
    private static readonly string[] SkipContains = ["БЕЗНАЛ","НАЛИЧ","ОПЛАТ","СДАЧА","ПОЛУЧЕНО"];

    internal static bool ShouldSkipRow(string upper) =>
        (upper.Contains("НАЛОГИ", StringComparison.Ordinal) && ReceiptClassifier.Search(upper,@"СУММ[АЯН]\s+НДС\b") && !PurchaseQuantityParser.PurchaseQuantity(upper).Found)
        || SkipStarts.Any(s=>upper.StartsWith(s,StringComparison.Ordinal))
        || SkipContains.Any(s=>upper.Contains(s,StringComparison.Ordinal));

    internal static bool IsSuspiciousLatinName(string letters) => letters.Length is >=1 and <=3 && letters.All(c=>c is >= 'A' and <= 'Z' or >= 'a' and <= 'z');
    private static string Letters(string name)=>Regex.Replace(name,@"[^А-Яа-яA-Za-z]","",Options);

    internal static ReceiptItem? ParseProductRow(string row, string? lastName = null)
    {
        var normalized=TextNormalizer.NormalizeOcr(row);
        if(ShouldSkipRow(TextNormalizer.NormalizeHeader(normalized))) return null;
        var (match,quantity)=PurchaseQuantityParser.Parse(normalized);
        string name=match is null?normalized:normalized[..match.Index]+" "+normalized[(match.Index+match.Length)..];
        var prices=Prices.Matches(name).Select(m=>PythonNumeric.ParseFloat(m.Groups[1].Value)).ToArray();
        if(prices.Length==0)return null;
        double price=prices.Length>=2?prices[^2]:prices[0];
        double total=prices.Length>=2?prices[^1]:price*quantity;
        if(!double.IsFinite(price)||!double.IsFinite(total))return null;
        name=TextNormalizer.CleanEdges(Prices.Replace(VatFallback.Replace(Vat.Replace(name,""),""),""));
        string letters=Letters(name);
        if(IsSuspiciousLatinName(letters))
        {
            name=!string.IsNullOrEmpty(lastName)?lastName:"Товар";
            letters=Letters(name);
        }
        if(letters.Length<2&&match is null)return null;
        if(letters.Length<2&&!string.IsNullOrEmpty(lastName)){name=lastName;letters=Letters(name);}
        if(letters.Length<2)name="Товар";
        return new ReceiptItem{Name=ReceiptNameCorrector.FixName(name),NameRaw=name,Quantity=quantity,Price=price,Total=total};
    }
}
