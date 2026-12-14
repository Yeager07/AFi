using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class DamagedTableRecoveryTests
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
    public static IEnumerable<object[]> DiscountCases()
    {
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,50.0d,50.0d,null,null,null),new ExpectedItem("БАТОН","БАТОН",2.0d,25.0d,50.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ЦЕНА ДО СКИДКИ СКИДКА ЦЕНА КОЛ-ВО","ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,50.0d,50.0d,null,null,null),new ExpectedItem("БАТОН","БАТОН",2.0d,25.0d,50.0d,null,null,null)}};
        yield return new object[]{new string[]{"ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"ЧЕК","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"ВОЗВРАТ ПРИХОДА","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","Д0 СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,50.0d,50.0d,null,null,null),new ExpectedItem("БАТОН","БАТОН",2.0d,25.0d,50.0d,null,null,null)}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 49.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 99.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.0","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 99.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 1.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","Б6ЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК/ПРИХОД","ДО СКИДКИ СКИДКА ИТОГО","МОЛОКО","НДС 10% 1 ШТ × 60.00 50.00 50.00","ПОСТОРОННЯЯ СУММА 1.00","БАТОН","НДС 10% 2 ШТ × 30.00 25.00 50.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00 НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
    }
    [Theory,MemberData(nameof(DiscountCases))]
    public void DiscountMatchesPython(string[] lines,ExpectedItem[] expected)=>Check(expected,DamagedTableRecovery.RecoverDiscountTable(lines.Select(s=>R(B(s))).ToArray(),(_,_)=>false,_=>false));
    public static IEnumerable<object[]> StandardCases()
    {
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,"1J.99"),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},1,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,"1J.99"),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},2,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},3,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 11.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,null),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 12.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,12.99d,null),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,1.99d,null),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 12.99 11.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,12.99d,null,null),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 2J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1X.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 0 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1.5 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 2 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 0.00 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 0.00","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 112.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 112.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99","ВОЗВРАТ"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99","НАЛИЧНЫМИ 0.00"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","111.99","ИТОГ","НАЛОГИ","111.99","ОПЛАТА: БЕЗНАЛИЧНЫМИ"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,"1J.99"),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","[М+] 1234","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,"1J.99"),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},4,new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,11.99d,11.99d,null,null,"1J.99"),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,null,null,null)}};
        yield return new object[]{new string[]{"1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},5,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","ИТОГ 111.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 11.99 1J.99","БАТОН 2 ШТ × 50.00 100.00","ИТОГ 111.99","НАЛОГИ","X","X","X","X","ОПЛАТА: БЕЗНАЛИЧНЫМИ 111.99"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 50.00 51.00","БАТОН 1 ШТ × 50.00 51.00","ИТОГ 101.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 101.00"},0,new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","МОЛОКО 1 ШТ × 50.00 51.00","ИТОГ 450.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 450.00"},0,new ExpectedItem[]{}};
    }
    [Theory,MemberData(nameof(StandardCases))]
    public void StandardMatchesPython(string[] lines,int variant,ExpectedItem[] expected)
    {
        var labels=variant==1?new[]{"НАИМЕНОВАНИЕ","НДС","ЦЕНА","СТОИМОСТЬ"}:new[]{"НАИМЕНОВАНИЕ","НДС","КОЛ-ВО","ЦЕНА"};
        var rows=new[]{R(B("КАССОВЫЙ ЧЕК ПРИХОД")),R(labels.Select((s,i)=>B(s,i*30,20)).ToArray())}.Concat(lines.Select((s,i)=>R(B(s,50,40+i*20)))).ToArray();
        var weak=new List<OcrBlock>();if(variant!=2)weak.Add(variant==1?B("КОЛ-ВО",45,20,.55):B("СТОММО1Ь",105,20,.55));
        if(variant==3)weak.Add(B("СТОИМОСТЬ",110,20,.55));
        if(variant is 4 or 5)weak.Add(B("МОЛОКО НДС10%",35,40,.55));if(variant==5)weak.Add(B("КЕФИР НДС10%",35,40,.55));
        Check(expected,DamagedTableRecovery.RecoverStandardTable(rows,weak,(_,_)=>false,_=>false));
    }
}
