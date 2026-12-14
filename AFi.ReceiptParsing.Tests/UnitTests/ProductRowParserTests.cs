using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ProductRowParserTests
{
    public static IEnumerable<object?[]> Cases()
    {
        yield return new object?[]{"",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"МОЛОКО",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"МОЛОКО 104.99",null,"МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 104.99 104.99",null,"МОЛОКО","МОЛОКО",1.0d,104.99d,104.99d};
        yield return new object?[]{"ГРУДКА 0.954 КГ × 339.99 324.35 НДС 10%",null,"ГРУДКА","ГРУДКА",0.954d,339.99d,324.35d};
        yield return new object?[]{"БАНАНЫ 1.258 КГ 139.99 176.11",null,"БАНАНЫ","БАНАНЫ",1.258d,139.99d,176.11d};
        yield return new object?[]{"КАРТОФЕЛЬ 2.О20 КГ × 49.99 100.98",null,"КАРТОФЕЛЬ","КАРТОФЕЛЬ",2.02d,49.99d,100.98d};
        yield return new object?[]{"МОЛОКО 0.5 Л 1 ШТ × 100.00 100.00",null,"МОЛОКО 0.5 Л","МОЛОКО 0.5 Л",1.0d,100.0d,100.0d};
        yield return new object?[]{"МОЛОКО 500 Г 1 ШТ × 100.00 100.00",null,"МОЛОКО 500 Г","МОЛОКО 500 Г",1.0d,100.0d,100.0d};
        yield return new object?[]{"КЕФИР 1.5 Л 70.00",null,"КЕФИР 1.5 Л","КЕФИР 1.5 Л",1.0d,70.0d,70.0d};
        yield return new object?[]{"МОЛОКО 0.5 ML 90.00",null,"МОЛОКО 0.5 ML","МОЛОКО 0.5 ML",1.0d,90.0d,90.0d};
        yield return new object?[]{"НОГУРТ 1 ШТ × 94.99 94.99",null,"ЙОГУРТ","НОГУРТ",1.0d,94.99d,94.99d};
        yield return new object?[]{"ЧОКО БОМ 1 ШТ × 60.00 60.00",null,"ЧОКО БОЙ","ЧОКО БОМ",1.0d,60.0d,60.0d};
        yield return new object?[]{"МОЛОЧКО 1 ШТ × 70.00 70.00",null,"МОЛОЧКО","МОЛОЧКО",1.0d,70.0d,70.0d};
        yield return new object?[]{"ПАСТИЛА 1 ШТ × 40.00 40.00",null,"ПАСТИЛА","ПАСТИЛА",1.0d,40.0d,40.0d};
        yield return new object?[]{"ПЕЧЕНЬ 1 ШТ × 50.00 50.00",null,"ПЕЧЕНЬ","ПЕЧЕНЬ",1.0d,50.0d,50.0d};
        yield return new object?[]{"МОЛОКО 2 ШТ × 50.00",null,"МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d};
        yield return new object?[]{"МОЛОКО 2 ШТ × 50.00 99.00",null,"МОЛОКО","МОЛОКО",2.0d,50.0d,99.0d};
        yield return new object?[]{"МОЛОКО 2 ШТ × 60.00 50.00 100.00",null,"МОЛОКО","МОЛОКО",2.0d,50.0d,100.0d};
        yield return new object?[]{"МОЛОКО 0.33 КГ × 9.99",null,"МОЛОКО","МОЛОКО",0.33d,9.99d,3.2967000000000004d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 0.00 0.00",null,"МОЛОКО","МОЛОКО",1.0d,0.0d,0.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 99,99 99,99",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"1 ШТ × 100.00 100.00",null,"Товар","Товар",1.0d,100.0d,100.0d};
        yield return new object?[]{"1 ШТ × 100.00 100.00","МОЛОКО","МОЛОКО","МОЛОКО",1.0d,100.0d,100.0d};
        yield return new object?[]{"100.00 100.00","МОЛОКО",null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"A 100.00",null,"Товар","Товар",1.0d,100.0d,100.0d};
        yield return new object?[]{"AB 100.00",null,"Товар","Товар",1.0d,100.0d,100.0d};
        yield return new object?[]{"ABC 100.00","МОЛОКО","МОЛОКО","МОЛОКО",1.0d,100.0d,100.0d};
        yield return new object?[]{"ABCD 100.00",null,"ABCD","ABCD",1.0d,100.0d,100.0d};
        yield return new object?[]{"А 1 ШТ × 100.00",null,"Товар","Товар",1.0d,100.0d,100.0d};
        yield return new object?[]{"А 1 ШТ × 100.00","БАТОН","БАТОН","БАТОН",1.0d,100.0d,100.0d};
        yield return new object?[]{"А 100.00","БАТОН",null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"Ё 1 ШТ × 100.00",null,"Товар","Товар",1.0d,100.0d,100.0d};
        yield return new object?[]{"МОЛОКО HAC10% 1 ШТ × 10.00 10.00",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
        yield return new object?[]{"МОЛОКО НДС20Ъ 1 ШТ × 10.00 10.00",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
        yield return new object?[]{"НАЛОГИ СУММА НДС 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"СКИДКА 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"БОНУС 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"БАЛАНС 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"ВКЛЮЧАЯ 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"СУММА 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"КОМИССИЯ 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"БЕЗНАЛИЧНЫМИ 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"НАЛИЧНЫМИ 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"ОПЛАТА 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"СДАЧА 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"ПОЛУЧЕНО 10.00",null,null,null,0.0d,0.0d,0.0d};
        yield return new object?[]{"МОЛОКО 0.5 КХ × 100.00 50.00",null,"МОЛОКО","МОЛОКО",0.5d,100.0d,50.0d};
        yield return new object?[]{"МОЛОКО 0.5 КХ × 100.00 51.00",null,"МОЛОКО КХ ×","МОЛОКО КХ ×",1.0d,100.0d,51.0d};
        yield return new object?[]{"МОЛОКО 0.В КГ × 100.00 80.00",null,"МОЛОКО","МОЛОКО",0.8d,100.0d,80.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 10.00 10.00 НДС 22%",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
        yield return new object?[]{"  ** МОЛОКО ** 1 ШТ × 10.00 10.00",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
        yield return new object?[]{"1 ШТ × 10.00","","Товар","Товар",1.0d,10.0d,10.0d};
        yield return new object?[]{"ABC 10.00","","Товар","Товар",1.0d,10.0d,10.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 10.00 10.00 [М+]",null,"МОЛОКО [М+]","МОЛОКО [М+]",1.0d,10.0d,10.0d};
        yield return new object?[]{"МОЛОКО 3.2% 1 ШТ × 100.00 100.00",null,"МОЛОКО %","МОЛОКО %",1.0d,100.0d,100.0d};
        yield return new object?[]{"МОЛОКО 1.000 КГ 100.00 100.00",null,"МОЛОКО","МОЛОКО",1.0d,100.0d,100.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ 2 ШТ × 50.00 100.00",null,"МОЛОКО 1 ШТ","МОЛОКО 1 ШТ",2.0d,50.0d,100.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ × 10.00 10.00",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
        yield return new object?[]{"МОЛОКО 1 ШТ × ١٠.٠٠ ١٠.٠٠",null,"МОЛОКО","МОЛОКО",1.0d,10.0d,10.0d};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(string text,string? lastName,string? name,string? raw,double quantity,double price,double total)
    {
        var r=ProductRowParser.ParseProductRow(text,lastName);
        if(name is null){Assert.Null(r);return;}
        Assert.NotNull(r);Assert.Equal(name,r.Name);Assert.Equal(raw,r.NameRaw);
        Assert.Equal(quantity,r.Quantity);Assert.Equal(price,r.Price);Assert.Equal(total,r.Total);Assert.Null(r.AdditionalFields);
    }
}
