using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class TicketParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total);
    private static OcrRow Row(string text)=>new(){Blocks=[new OcrBlock{Text=text,Confidence=1,BoundingBox=[new(0,0),new(100,0),new(100,10),new(0,10)]}]};
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{0,new string[]{"1. БИЛЕТ НА КОНЦЕРТ 100.00 2.00 200.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ НА КОНЦЕРТ","БИЛЕТ НА КОНЦЕРТ",2.0d,100.0d,200.0d)}};
        yield return new object[]{0,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 100.00 100.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"1.БИЛЕТ 100.00 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"БИЛЕТ 100.00 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"1. А 100.00 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 1.00 100.00 2.00 200.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",2.0d,100.0d,200.0d)}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 0.00 0.00 0.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",0.0d,0.0d,0.0d)}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 100.00 0.50 50.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",0.5d,100.0d,50.0d)}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 100.00 2.00 199.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",2.0d,100.0d,199.0d)}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ 100,00 100,00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ НА КОНЦЕРТ 100.00 2.00 200.00","2. БИЛЕТ 50.00 50.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ НА КОНЦЕРТ","БИЛЕТ НА КОНЦЕРТ",2.0d,100.0d,200.0d),new ExpectedItem("БИЛЕТ","БИЛЕТ",1.0d,50.0d,50.0d)}};
        yield return new object[]{0,new string[]{"1. БИЛЕТ ٢.٠٠ ٢.٠٠"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",1.0d,2.0d,2.0d)}};
        yield return new object[]{0,new string[]{" 1.  БИЛЕТ 100.00 100.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ","БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{new ExpectedItem("Билет на автобус","БИЛЕТ НА АВТОБУС",1.0d,735.0d,735.0d)}};
        yield return new object[]{1,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","ОТКАЗАНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","НЕ ВЫПОЛНЕНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","БИЛЕТ НА АВТОБУС"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","СТОИМОСТЬ ПО ТАРИФУ 735"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","1X 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00","КАССОВЫЙ ЧЕК/ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 734","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","0X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","101X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","2X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","734.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 734.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 734.00"},new ExpectedItem[]{}};
        yield return new object[]{2,new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 735","КАССОВЫЙ ЧЕК/ПРИХОД","БИЛЕТ ПАССАЖИРСКИЙ","1X 735.00","735.00","ИТОГ 735.00","ПОЛУЧЕНО: 735.00"},new ExpectedItem[]{new ExpectedItem("Билет на автобус","БИЛЕТ НА АВТОБУС",1.0d,735.0d,735.0d)}};
        yield return new object[]{2,new string[]{"БИЛЕТ","2 X 800.00 1600.00"},new ExpectedItem[]{new ExpectedItem("Билет","Билет",2.0d,800.0d,1600.0d)}};
        yield return new object[]{2,new string[]{"БИЛЕТ","1 X 1800.00 1800.00"},new ExpectedItem[]{new ExpectedItem("Билет","Билет",1.0d,1800.0d,1800.0d)}};
        yield return new object[]{2,new string[]{"БИЛЕТ","2 X 800.00 1599.00"},new ExpectedItem[]{}};
        yield return new object[]{2,new string[]{"КАССОВЫЙ ЧЕК","АГЕНТ","1. БИЛЕТ НА КОНЦЕРТ 100.00 2.00 200.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ НА КОНЦЕРТ","БИЛЕТ НА КОНЦЕРТ",2.0d,100.0d,200.0d)}};
        yield return new object[]{2,new string[]{"КАССОВЫЙ ЧЕК","АГЕНТ","1. БИЛЕТ НА КОНЦЕРТ 100.00 2.00 200.00","БИЛЕТ","1 X 50.00 50.00"},new ExpectedItem[]{new ExpectedItem("БИЛЕТ НА КОНЦЕРТ","БИЛЕТ НА КОНЦЕРТ",2.0d,100.0d,200.0d)}};
        yield return new object[]{2,new string[]{"КАССОВЫЙ ЧЕК","АГЕНТ","1. БИЛЕТ НА КОНЦЕРТ 100.00 2.00 200.00","ВОЗВРАТ ПРИХОДА"},new ExpectedItem[]{}};
        yield return new object[]{2,new string[]{"МОЛОКО 100.00"},new ExpectedItem[]{}};
        yield return new object[]{2,new string[]{},new ExpectedItem[]{}};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(int mode,string[] lines,ExpectedItem[] expected)
    {
        var rows=lines.Select(Row).ToArray();
        var actual=mode switch {0=>TicketParser.ParseTickets(rows),1=>TicketParser.ParseTransportTicket(rows),_=>TicketParser.ParseTicketCandidates(rows)};
        Assert.Equal(expected,actual.Select(i=>new ExpectedItem(i.Name,i.NameRaw,i.Quantity,i.Price,i.Total)).ToArray());
        Assert.All(actual,i=>Assert.Null(i.AdditionalFields));
    }
    [Fact]
    public void RejectsNonFiniteAmounts()
    {
        Assert.Empty(TicketParser.ParseTickets([Row("1. БИЛЕТ "+new string('9',400)+".00 50.00")]));
    }
}
