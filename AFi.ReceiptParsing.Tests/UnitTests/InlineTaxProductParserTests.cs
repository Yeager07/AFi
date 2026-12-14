using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class InlineTaxProductParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total,double? PriceRaw,double? TotalRaw,double? PaymentRaw);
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
            Assert.Equal(e.PaymentRaw,Number("payment_raw"));
            Assert.Equal((e.PriceRaw.HasValue?1:0)+(e.TotalRaw.HasValue?1:0)+(e.PaymentRaw.HasValue?1:0),a.AdditionalFields?.Count??0);
        }
    }
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{0,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТКЛОНЕНО"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 99.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 99.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{1,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ОТКЛОНЕНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 99.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","ИТОГ 99.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","МОЛОКО НДС: 10% 50.00 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 3 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 0.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. ЛАПИА НДС: 22% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("ЛАПША","ЛАПИА",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. ХАЧАПУРИ CbPOM НДС: 20% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("ХАЧАПУРИ С СЫРОМ","ХАЧАПУРИ CbPOM",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. ABC НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 18% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","БАНКОВСКИЕ ОПЛАТЫ","ТЕРМИНАЛ: 123","СУММА(РУБ): 100.00","ОДОБРЕНО","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 101.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,101.0d)}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ТЕРМИНАЛ: 123","СУММА(РУБ): 100.00","ОДОБРЕНО","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 101.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","БАНКОВСКИЕ ОПЛАТЫ","СУММА(РУБ): 100.00","ОДОБРЕНО","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 101.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","БАНКОВСКИЕ ОПЛАТЫ","ТЕРМИНАЛ: 123","ОДОБРЕНО","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 101.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","БАНКОВСКИЕ ОПЛАТЫ","ТЕРМИНАЛ: 123","СУММА(РУБ): 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 101.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=99.99","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,99.99d,null)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=99.89","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 100.00*10T.=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,100.0d,100.0d,null,null,null)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00-100.-100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00-101.-100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2КГ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*0ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 Колбаски Дым4ики 50.00*2ШТ=100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("Колбаски Дымчики","Колбаски Дым4ики",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.0000.-100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 50.00*2ШТ=100.00","НАЛОГИ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"РН ККТ 1234567890","ЧЕК <ПРИХОД","ЧЕК <ПРИХОД","ШТ. МОЛОКО НДС: 10% 50.00 2 100.00","ИТОГО К ОПЛАТЕ 100.00","БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ ЧЕК","РН ККТ 1234567890","НДС 10% 123456 МОЛОКО 103.829.-415.28","ИТОГ 415.28","БЕЗНАЛИЧНЫМИ 415.28"},new ExpectedItem[]{}};
    }
    [Theory,MemberData(nameof(Cases))]
    public void MatchesPython(int mode,string[] lines,ExpectedItem[] expected)
    {
        var rows=lines.Select(s=>R(B(s))).ToArray();
        Check(expected,mode==0?InlineTaxProductParser.ParseInlineTaxProducts(rows):InlineTaxProductParser.ParseTaxPriceFirstProducts(rows));
    }
}
