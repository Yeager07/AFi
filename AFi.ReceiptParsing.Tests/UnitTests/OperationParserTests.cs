using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class OperationParserTests
{
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{},"",0d};
        yield return new object[]{0,new string[]{"ОПЛАТА","СУММА: 500.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","СУММА: 500.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","СУММА: 500.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ВОЗВРАТ"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ОТМЕНА"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ОТКАЗ"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","НЕ ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ОТКЛОНЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","НЕ ВЫПОЛНЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","КОМИССИЯ 10.00"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ИТОГ 499.00"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00","ОДОБРЕНО","ИТОГ 500.00"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 0.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: -500.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500,00","ОДОБРЕНО"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500 RUB","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.00 ₽","ОДОБРЕНО"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 1 500.00","ОДОБРЕНО"},"ОПЛАТА",1500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: abc","ОДОБРЕНО"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА: 500.01","ОДОБРЕНО"},"ОПЛАТА",500.01d};
        yield return new object[]{0,new string[]{"ОДОБРЕНО","СУММА: 500.00","ОПЛАТА","ТЕРМИНАЛ: 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{},"",0d};
        yield return new object[]{1,new string[]{"ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ВОЗВРАТ"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ОТМЕНА"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ОТКАЗ"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","НЕ ОДОБРЕНО"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ОТКЛОНЕНО"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","НЕ ВЫПОЛНЕНО"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","КОМИССИЯ 10.00"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ИТОГ 499.00"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00","НОМЕР ОПЕРАЦИИ В СБП 123","ИТОГ 500.00"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","0.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","-500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500,00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500 RUB","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.00 ₽","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","1 500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",1500.0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","abc","НОМЕР ОПЕРАЦИИ В СБП 123"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА","500.01","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.01d};
        yield return new object[]{1,new string[]{"НОМЕР ОПЕРАЦИИ В СБП 123","500.00","СУММА ПЕРЕВОДА","ПЕРЕВОД ПО СБП","ЧЕК ПО ОПЕРАЦИИ"},"",0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","500.00","СУММА","ОДОБРЕНО"},"ОПЛАТА",500.0d};
        yield return new object[]{0,new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","500.00","СУММА","600.00","ОДОБРЕНО"},"",0d};
        yield return new object[]{1,new string[]{"ЧЕК ПО ОПЕРАЦИИ","ПЕРЕВОД ПО СБП","СУММА ПЕРЕВОДА: 500.00","НОМЕР ОПЕРАЦИИ В СБП 123"},"ПЕРЕВОД ПО СБП",500.0d};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(int mode,string[] lines,string raw,double amount)
    {
        var rows=lines.Select((s,i)=>new OcrRow{Blocks=[new OcrBlock{Text=s,Confidence=1,BoundingBox=[new(0,i*20),new(100,i*20),new(100,i*20+10),new(0,i*20+10)]}]}).ToArray();
        var items=mode==0?OperationParser.ParseTerminalPayment(rows):OperationParser.ParseBankTransfer(rows);
        if(amount==0){Assert.Empty(items);return;}
        var item=Assert.Single(items);
        Assert.Equal(mode==0?"Оплата через терминал":"Перевод по СБП",item.Name);
        Assert.Equal(raw,item.NameRaw);Assert.Equal(1d,item.Quantity);Assert.Equal(amount,item.Price);Assert.Equal(amount,item.Total);Assert.Null(item.AdditionalFields);
    }
}
