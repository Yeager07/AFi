using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ProductTableParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total,double? TotalRaw);
    private static OcrBlock B(string text,double x=0,double y=0)=>new(){Text=text,Confidence=1,BoundingBox=[new(x,y),new(x+10,y),new(x+10,y+10),new(x,y+10)]};
    private static OcrRow R(params OcrBlock[] b)=>new(){Blocks=b};
    private static IReadOnlyList<ReceiptItem> Parse(params OcrRow[] rows)=>ProductTableParser.ParseProducts(rows,(_,_)=>false,_=>false);
    private static void Check(ExpectedItem e,ReceiptItem a)
    {
        Assert.Equal(e.Name,a.Name);Assert.Equal(e.Raw,a.NameRaw);Assert.Equal(e.Quantity,a.Quantity);Assert.Equal(e.Price,a.Price);Assert.Equal(e.Total,a.Total);
        if(e.TotalRaw.HasValue){Assert.NotNull(a.AdditionalFields);Assert.Equal(e.TotalRaw.Value,a.AdditionalFields["total_raw"].GetDouble());}
        else Assert.Null(a.AdditionalFields);
    }
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{new string[]{},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 104.99 104.99"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"МОЛОКО 1 ШТ × 104.99 104.99","НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99","ИТОГ 104.99","МОЛОКО 1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО","1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО","НДС 10%","1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО","СКИДКА","1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99","БАТОН 2 ШТ × 50.00 99.00","ИТОГ 203.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null),new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,99.0d)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","99.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 99.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00","ИТОГ 99.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 50.00 99.00","50.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 50.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",1.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 1 ШТ × 2 ШТ × 50.00 99.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН 1 ШТ ×","БАТОН 1 ШТ ×",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.99","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.98","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,99.98d)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","МОЛОКО 1 ШТ × 104.99 104.99","204.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 204.99"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,100.0d,99.0d),new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","МОЛОКО 104.99","204.99","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 204.99"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null),new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","МОЛОКО 1 ШТ × 0.00 0.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null),new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,0.0d,0.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО","ABC 10.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99","КАССИР","БАТОН 2 ШТ × 50.00 99.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99","СДАЧА 5.00","БАТОН 2 ШТ × 50.00 99.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99","ИТОГ КОМИССИЯ 1.00","БАТОН 2 ШТ × 50.00 99.00"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","НАЛОГИ СУММА НДС 10.00","МОЛОКО 1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","МОЛОКО","БАТОН","1 ШТ × 10.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",1.0d,10.0d,10.0d,null)}};
        yield return new object[]{new string[]{"ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 104.99 104.99"},new ExpectedItem[]{new ExpectedItem("МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d,null)}};
        yield return new object[]{new string[]{"НАЙМЕНОВАНИЕ","БАТОН 2 ШТ × 50.00 99.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАНАНЫ 1.258 КГ × 139.99 176.11"},new ExpectedItem[]{new ExpectedItem("БАНАНЫ","БАНАНЫ",1.258d,139.99d,176.11d,null)}};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","БАТОН 2 ШТ × 50.00 99.00","100.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00","ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00"},new ExpectedItem[]{new ExpectedItem("БАТОН","БАТОН",2.0d,50.0d,99.0d,null)}};
    }
    [Theory,MemberData(nameof(Cases))]
    public void MatchesPython(string[] lines,ExpectedItem[] expected)
    {
        var actual=Parse(lines.Select(s=>R(B(s))).ToArray());Assert.Equal(expected.Length,actual.Count);
        for(int i=0;i<expected.Length;i++)Check(expected[i],actual[i]);
    }
    public static IEnumerable<object[]> MultilineCases()
    {
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",0,50,50,80,15,15,new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null)};
        yield return new object[]{"МОЛОКО","НДС 22% 2 ШТ ×","50.00","100.00",0,50,50,80,15,15,new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d,null)};
        yield return new object[]{"МОЛОКО","2 ШТ","50.00","100.00",0,50,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","99.98",0,50,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","99.99",0,50,50,80,15,15,new ExpectedItem("МОЛОКО","МОЛОКО",2.0d,50.0d,99.99d,null)};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",0,50,50,80,21,21,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",0,50,50,80,15,26,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",50,0,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",0,50,80,50,15,15,null!};
        yield return new object[]{"ИТОГ МОЛОКО","2 ШТ ×","50.00","100.00",0,50,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50,00","100.00",0,50,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","0.00","0.00",0,50,50,80,15,15,null!};
        yield return new object[]{"МОЛОКО","2 ШТ ×","50.00","100.00",0,50,50,80,0,0,null!};
        yield return new object[]{"ABC","2 ШТ ×","50.00","100.00",0,50,50,80,15,15,null!};
    }
    [Theory,MemberData(nameof(MultilineCases))]
    public void MultilineMatchesPython(string name,string qty,string price,string total,int x1,int x2,int x3,int x4,int y3,int y4,ExpectedItem? expected)
    {
        var row=R(B(name,x1),B(qty,x2));var next=R(B(price,x3,y3),B(total,x4,y4));
        var actual=ProductTableParser.RecoverMultilineProduct(row,next);
        if(expected is null){Assert.Null(actual);return;}Assert.NotNull(actual);Check(expected,actual);
        var items=Parse(R(B("НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ")),row,next,R(B("ИТОГ 100.00")));
        Assert.Single(items);Check(expected,items[0]);
    }
}
