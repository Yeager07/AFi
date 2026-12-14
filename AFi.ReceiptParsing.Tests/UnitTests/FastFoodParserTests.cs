using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class FastFoodParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total,double? TotalRaw);
    private static OcrBlock B(string text,double x=0,double y=0,double w=100)=>new(){Text=text,Confidence=1,BoundingBox=[new(x,y),new(x+w,y),new(x+w,y+10),new(x,y+10)]};
    private static OcrRow R(OcrBlock b)=>new(){Blocks=[b]};
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","ИТОГ 122.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","БЕЗНАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","ИТОГ 122.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","БЕЗНАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 1 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",1.0d,122.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 0 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 3 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 10% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 0.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122,00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 Р","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 P","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","ABC 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 21.99 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 21.98 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 21.97 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 10% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22%","2 122.00 ₽","22%","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ЛИШНЯЯ СТРОКА","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","НАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 2 122.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 121.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НАС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НОС 22% 61.00 *2Т=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61,00 *2ШТ=122,00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=121.99","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *0ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 0.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 20% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","Bonnep с сыром НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Воппер с сыром","Bonnep с сыром",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР","НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",2.0d,61.0d,122.0d,null)}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР","ДРУГОЙ БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","НАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 121.99","ККТ","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 1 75.00 ₽","СЕРВИСНЫЙ СБОР 22% 1 17.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("БУРГЕР","БУРГЕР",1.0d,75.0d,75.0d,null),new ExpectedItem("СЕРВИСНЫЙ СБОР","СЕРВИСНЫЙ СБОР",1.0d,47.0d,47.0d,17.0d)}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 1 75.00 ₽","СЕРВИСНЫЙ СБОР 22% 1 17.00 ₽","СУММА НДС 22% 20.00 ₽","ИТОГ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 1 75.00 ₽","СЕРВИСНЫЙ СБОР 22% 1 18.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","БУРГЕР 22% 1 75.00 ₽","ДОСТАВКА 22% 1 17.00 ₽","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"BURGERKING","ККТ","СМЕНА N 1","КАРТОФЕЛЬ 22% 2 122.00 ₽","СТАНДАРТ 22%","СУММА НДС 22% 22.00 ₽","ИТОГ 122.00 ₽","БЕЗНАЛИЧНЫМИ 122.00 ₽","СОХРАНИТЬ ЧЕК"},new ExpectedItem[]{new ExpectedItem("КАРТОФЕЛЬ СТАНДАРТ","КАРТОФЕЛЬ СТАНДАРТ",2.0d,61.0d,122.0d,null)}};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(int mode,string[] lines,ExpectedItem[] expected)
    {
        var rows=lines.Select((s,i)=>R(B(s,y:i*40))).ToArray();
        var actual=mode==0?FastFoodParser.ParseFastFoodOrder(rows):FastFoodParser.ParseFastFoodFiscal(rows);
        Assert.Equal(expected.Length,actual.Count);
        for(int i=0;i<expected.Length;i++)
        {
            var e=expected[i];var a=actual[i];Assert.Equal(e.Name,a.Name);Assert.Equal(e.Raw,a.NameRaw);Assert.Equal(e.Quantity,a.Quantity);Assert.Equal(e.Price,a.Price);Assert.Equal(e.Total,a.Total);
            if(e.TotalRaw.HasValue)Assert.Equal(e.TotalRaw.Value,a.AdditionalFields!["total_raw"].GetDouble());else Assert.Null(a.AdditionalFields);
        }
    }
    [Fact]
    public void SplitPaymentRequiresNeighbourGeometry()
    {
        var rows=new[]{R(B("РЕСТОРАН БУРГЕР КИНГ")),R(B("БУРГЕР НДС 22% 61.00 *2ШТ=122.00")),R(B("ИТОГ 122.00")),R(B("122.00",x:200,y:100)),R(B("БЕЗНАЛИЧНЫМИ",x:0,y:104)),R(B("ККТ")),R(B("ПРИХОД"))};
        Assert.True(FastFoodParser.FastFoodSplitPayment(rows,2,122m));Assert.Single(FastFoodParser.ParseFastFoodFiscal(rows));
        rows[3]=R(B("122.00",x:200,y:120));Assert.False(FastFoodParser.FastFoodSplitPayment(rows,2,122m));Assert.Empty(FastFoodParser.ParseFastFoodFiscal(rows));
    }
}
