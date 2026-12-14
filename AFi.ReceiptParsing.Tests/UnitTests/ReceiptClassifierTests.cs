using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptClassifierTests
{
    private static OcrRow[] Rows(string[] lines) => lines.Select(s=>new OcrRow { Blocks=new[]{new OcrBlock { Text=s, Confidence=1, BoundingBox=[new(0,0),new(10,0),new(10,10),new(0,10)] }} }).ToArray();

    public static IEnumerable<object[]> ClassificationCases()
    {
        yield return new object[]{new string[]{},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГ 20.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"ИТОГ КОМИССИЯ 20.00"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГ БОНУСЫ 20.00"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГ БАЛЛЫ 20.00"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГ СКИДКА 20.00"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГО К ОПЛАТЕ: 20.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"БЛАНК-ЗАКАЗ"},ReceiptType.Form};
        yield return new object[]{new string[]{"БЛАНК-3АКАЗ №1"},ReceiptType.Form};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ","БЛАНК-ЗАКАЗ"},ReceiptType.Products};
        yield return new object[]{new string[]{"БИЛЕТ НА АВТОБУС","СТОИМОСТЬ ПО ТАРИФУ 100.00"},ReceiptType.Tickets};
        yield return new object[]{new string[]{"БИЛЕТ НА АВТОБУС"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","1. БИЛЕТ НА КОНЦЕРТ","АГЕНТ","ИТОГ 100.00"},ReceiptType.Tickets};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","1. БИЛЕТ НА КОНЦЕРТ","ИТОГ 100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"АПТЕКА","ИТОГ 100.00"},ReceiptType.Pharmacy};
        yield return new object[]{new string[]{"АПТЕЧНЫЙ ПУНКТ","КАССОВЫЙ ЧЕК"},ReceiptType.Pharmacy};
        yield return new object[]{new string[]{"МЕСТО РАСЧЕТОВ АПТЕКА","ЦЕНА СТОИМОСТЬ"},ReceiptType.Pharmacy};
        yield return new object[]{new string[]{"АПТЕКА"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ","АПТЕКА","ИТОГ 20.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"БУРГЕР РУС","ИТОГ 100.00"},ReceiptType.Fastfood};
        yield return new object[]{new string[]{"МЕСТО РАСЧЕТОВ БУРГЕР КИНГ","КАССОВЫЙ ЧЕК"},ReceiptType.Fastfood};
        yield return new object[]{new string[]{"МАКДОНАЛДС","ИТОГ 10.00"},ReceiptType.Fastfood};
        yield return new object[]{new string[]{"BURGERKING","ИТОГ 10.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"KFC","ИТОГ 10.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ","БУРГЕР КИНГ","ИТОГ 100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ИТОГ 100.00","СУММА ПЕРЕВОДА 100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ","СУММА ПЕРЕВОДА 100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"СУММА ПЕРЕВОДА: 100.00"},ReceiptType.Transfer};
        yield return new object[]{new string[]{"СУММА ПЕРЕВОДА"},ReceiptType.Transfer};
        yield return new object[]{new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП"},ReceiptType.Transfer};
        yield return new object[]{new string[]{"ПЕРЕВОД ПО СБП"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"НОМЕР ОПЕРАЦИИ 100"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","ОДОБРЕНО"},ReceiptType.Terminal};
        yield return new object[]{new string[]{"ТЕРМИНАЛ № 123","ОПЛАТА","ОТКАЗ"},ReceiptType.Terminal};
        yield return new object[]{new string[]{"ТЕРМИНАЛ: 123"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ОПЛАТА","ОДОБРЕНО"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","БИЛЕТ","2 X 10.00 20.00","ИТОГ 20.00"},ReceiptType.Tickets};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","БИЛЕТ","2 X 10.00 21.00","ИТОГ 21.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"БИЛЕТ","2 X 10.00 20.00"},ReceiptType.Tickets};
        yield return new object[]{new string[]{"БИЛЕТ","2 X 10.00 20.00","СУММА ПЕРЕВОДА 20.00"},ReceiptType.Transfer};
        yield return new object[]{new string[]{"НАИМЕНОВАНИЕ","БИЛЕТ","2 X 10.00 20.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","АПТЕКА","ИТОГ 20.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","СЛУЖЕБНАЯ СТРОКА","АПТЕКА","ИТОГ 20.00"},ReceiptType.Pharmacy};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","БИЛЕТ","ИТОГ 100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"ИТОГОВАЯ СТРОКА"},ReceiptType.Unknown};
        yield return new object[]{new string[]{"ИТОГ:100.00"},ReceiptType.Products};
        yield return new object[]{new string[]{"\u001cАПТЕКА\u001f","ИТОГ 20.00"},ReceiptType.Pharmacy};
        yield return new object[]{new string[]{"БИЛЕТ","1 × 10,00 10,00 ₽"},ReceiptType.Tickets};
    }
    [Theory]
    [MemberData(nameof(ClassificationCases))]
    public void ClassificationMatchesPython(string[] lines,ReceiptType expected) => Assert.Equal(expected,ReceiptClassifier.Classify(Rows(lines)));

    public static IEnumerable<object[]> TicketCases()
    {
        yield return new object[]{new string[]{},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00"},new double[]{1.0,20.0,20.0}};
        yield return new object[]{new string[]{"1. БИЛЕТ","2 × 20,00 40,00 RUB"},new double[]{2.0,20.0,40.0}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","2 X 10.00 20.00"},new double[]{1.0,20.0,20.0,2.0,10.0,20.0}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","ИТОГ 20.00"},new double[]{1.0,20.0,20.0}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","БИЛЕТ"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","БИЛЕТ","1 X 20.00 20.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","ИТОГ 20.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1.5 X 20.00 30.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","0 X 20.00 0.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 0.00 0.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 21.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.01"},new double[]{1.0,20.0,20.01}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.02"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","2 X повреждено"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","СТРОКА","2 X 10.00 20.00"},new double[]{1.0,20.0,20.0}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00","БИЛЕТ","2 X 10.00 20.00"},new double[]{1.0,20.0,20.0,2.0,10.0,20.0}};
        yield return new object[]{new string[]{"1 X 20.00 20.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 2O.00 20.00"},new double[]{}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 =20.00 РУБ."},new double[]{1.0,20.0,20.0}};
        yield return new object[]{new string[]{"БИЛЕТ","1 X 20.00 20.00 лишнее"},new double[]{}};
    }
    [Theory]
    [MemberData(nameof(TicketCases))]
    public void TicketStateMachineMatchesPython(string[] lines,double[] expected)
    {
        var items=MultilineTicketParser.Parse(Rows(lines));
        Assert.Equal(expected,items.SelectMany(i=>new[]{i.Quantity,i.Price,i.Total}).ToArray());
        Assert.All(items,i=>{Assert.Equal("Билет",i.Name);Assert.Equal("Билет",i.NameRaw);});
    }
    [Theory]
    [InlineData("ОДОБРЕНО",true)]
    [InlineData("ОДОБРЕНО!",true)]
    [InlineData("НЕ ОДОБРЕНО",false)]
    [InlineData("ОТКАЗ",false)]
    public void TerminalApprovalIsSeparateFromClassification(string status,bool expected)
    {
        var rows=Rows(["ТЕРМИНАЛ: 1","ОПЛАТА",status]);
        Assert.Equal(expected,ReceiptClassifier.IsTerminalReceipt(rows));
        Assert.Equal(ReceiptType.Terminal,ReceiptClassifier.Classify(rows));
    }
}
