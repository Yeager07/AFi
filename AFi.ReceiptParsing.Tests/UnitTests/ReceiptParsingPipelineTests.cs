using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class ReceiptParsingPipelineTests
{
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{new string[]{}, ReceiptType.Unknown, 0, 0d};
        yield return new object[]{new string[]{"НЕИЗВЕСТНЫЙ ДОКУМЕНТ"}, ReceiptType.Unknown, 0, 0d};
        yield return new object[]{new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО"}, ReceiptType.Terminal, 1, 500.0d};
        yield return new object[]{new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","НЕ ОДОБРЕНО"}, ReceiptType.Terminal, 0, 0d};
        yield return new object[]{new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"}, ReceiptType.Transfer, 1, 500.0d};
        yield return new object[]{new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00"}, ReceiptType.Transfer, 0, 0d};
        yield return new object[]{new string[]{"БИЛЕТ","2 X 800.00 1600.00"}, ReceiptType.Tickets, 1, 1600.0d};
        yield return new object[]{new string[]{"АПТЕКА","1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00"}, ReceiptType.Unknown, 0, 0d};
        yield return new object[]{new string[]{"КАССОВЫЙ ЧЕК","ПРИХОД","НАИМЕНОВАНИЕ КОЛ-ВО ЦЕНА СТОИМОСТЬ","МОЛОКО 1 ШТ × 100.00 100.00","ИТОГ 100.00"}, ReceiptType.Products, 1, 100.0d};
        yield return new object[]{new string[]{"РЕСТОРАН БУРГЕР КИНГ","БУРГЕР","НДС 22% 61.00 *2ШТ=122.00","ИТОГ 122.00","БЕЗНАЛИЧНЫМИ 122.00","ККТ","ПРИХОД"}, ReceiptType.Fastfood, 1, 122.0d};
        yield return new object[]{new string[]{"БЛАНК-ЗАКАЗ","ТОВАРЫ","ОПЛАТЫ","ИТОГО"}, ReceiptType.Form, 0, 0d};
        yield return new object[]{new string[]{"ИТОГ 100.00"}, ReceiptType.Products, 0, 0d};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void RoutesWithoutFallback(string[] lines, ReceiptType type, int count, double total)
    {
        var rows=lines.Select((s,i)=>new OcrRow{Blocks=[new OcrBlock{Text=s,Confidence=1,BoundingBox=[new(0,i*20),new(100,i*20),new(100,i*20+10),new(0,i*20+10)]}]}).ToArray();
        Assert.Equal(type,ReceiptClassifier.Classify(rows));
        var items=ReceiptParsingPipeline.ParseCandidates(rows);
        Assert.Equal(count,items.Count);
        Assert.Equal(total,items.Sum(x=>x.Total), 8);
    }
    [Fact]
    public void EmptyInputHasNoCandidates()
    {
        var rows=ReceiptParsingPipeline.Prepare([]);
        Assert.Empty(rows);
        Assert.Empty(ReceiptParsingPipeline.ParseCandidates(rows));
    }
}
