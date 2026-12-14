using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class PriceFirstProductParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total,double? PriceRaw,double? TotalRaw,string? TotalRawText);
    private static OcrBlock B(string text,double x=0,double y=0,double c=1)=>new(){Text=text,Confidence=c,BoundingBox=[new(x,y),new(x+10,y),new(x+10,y+10),new(x,y+10)]};
    private static OcrRow R(params OcrBlock[] b)=>new(){Blocks=b};
    private static void Check(ExpectedItem[] expected,IReadOnlyList<ReceiptItem> actual)
    {
        Assert.Equal(expected.Length,actual.Count);
        for(int j=0;j<expected.Length;j++)
        {
            var e=expected[j];var a=actual[j];Assert.Equal(e.Name,a.Name);Assert.Equal(e.Raw,a.NameRaw);Assert.Equal(e.Quantity,a.Quantity);Assert.Equal(e.Price,a.Price);Assert.Equal(e.Total,a.Total);
            double? Number(string k)=>a.AdditionalFields is not null&&a.AdditionalFields.TryGetValue(k,out var v)?v.GetDouble():null;
            Assert.Equal(e.PriceRaw,Number("price_raw"));Assert.Equal(e.TotalRaw,Number("total_raw"));
            Assert.Equal(e.TotalRawText,a.AdditionalFields is not null&&a.AdditionalFields.TryGetValue("total_raw_text",out var v)?v.GetString():null);
            Assert.Equal((e.PriceRaw.HasValue?1:0)+(e.TotalRaw.HasValue?1:0)+(e.TotalRawText is null?0:1),a.AdditionalFields?.Count??0);
        }
    }
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ВОЗВРАТ","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 Wr - 99.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,99.0d,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50,00 * 2 ШТ = 100 00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 MT = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 0 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 0.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 КГ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 90.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,90.0d,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","Вола минеральная 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("Вода минеральная","Вола минеральная",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","Сам- болы с курицей и соусом Никей 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("Суши-болы с курицей и соусом Никей","Сам- болы с курицей и соусом Никей",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","Сши болы с курицей и соусом Никей 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("Суши-болы с курицей и соусом Никей","Сши болы с курицей и соусом Никей",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","Капучино Миндальное. Миндаль> 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("Капучино Миндальное. Миндаль","Капучино Миндальное. Миндаль>",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","ABC 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","СКИДКА 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НАС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС 10%","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ -100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ −100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 99.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ: 100,00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ =100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ -100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 99.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","НАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100,00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00",""},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","БАТОН 10.00 * 1 ШТ = 10.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","БАТОН 10.00 * 1 ШТ = 10.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 110.00","БЕЗНАЛИЧНЫМИ 110.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null),new ExpectedItem("БАТОН","БАТОН",1.0d,10.0d,10.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","БАТОН 10.00 * 1 КГ = 10.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 99.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","НЕ ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 99.00","= 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 99.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00","БЕЗНАЛИЧНЫМИ 99.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00","СДАЧА 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ГРИХОД","ОНЛАЙН-КАССА","МНН 1234567890","РН ККТ 1234567890","МОЛОКО 50.00 * 2 ШТ = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","ПАО СБЕРБАНК","СУММА <РУБ>: 100.00","ОДОБРЕНО","СУММА БЕЗ НДС 100.00","= 100.00","ОДОБРЕНО"},new ExpectedItem[]{}};
    }
    [Theory,MemberData(nameof(Cases))]
    public void MatchesPython(string[] lines,ExpectedItem[] expected)
    {
        var rows=lines.Select(s=>R(B(s))).ToArray();
        Check(expected,PriceFirstProductParser.ParsePriceFirstProducts(rows,_=>false));
    }
    [Fact]
    public void ExplicitExpectedRequiresMatchingHyphenMarker()
    {
        var rows=new[]{R(B("КАССОВЫЙ ЧЕК")),R(B("ПРИХОД")),R(B("МОЛОКО 50.00 * 2 ШТ = 100.00")),R(B("НДС НЕ ОБЛАГАЕТСЯ")),R(B("ИТОГ -100.00")),R(B("БЕЗНАЛИЧНЫМИ 100.00"))};
        Assert.True(PriceFirstProductParser.ConfirmPriceFirst(rows,100m,_=>false));
        Assert.False(PriceFirstProductParser.ConfirmPriceFirst(rows,99m,_=>false));
        rows[4]=R(B("ИТОГ 100.00"));
        Assert.False(PriceFirstProductParser.ConfirmPriceFirst(rows,100m,_=>false));
    }
}
