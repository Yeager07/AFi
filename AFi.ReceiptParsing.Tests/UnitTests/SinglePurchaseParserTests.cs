using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class SinglePurchaseParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total);
    private static OcrBlock B(string text,double x=0,double y=0,double w=100,double confidence=1)=>new(){Text=text,Confidence=confidence,BoundingBox=[new(x,y),new(x+w,y),new(x+w,y+10),new(x,y+10)]};
    private static OcrRow R(OcrBlock b)=>new(){Blocks=[b]};
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","СДАЧА 0.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ИТОГ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 99.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 0","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 99.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ВОЗВРАТ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ОТМЕНА"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ОТКАЗ"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","НЕ ОДОБРЕНО"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","НАЛИЧНЫМИ 0.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","СДАЧА 0.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД","ИТОГ 100.00"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 99.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 0","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 99.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА N1 СМЕНА А N2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","МЯСНЫЕ ПОЛУФАБРИКАТЫ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("МЯСНЫЕ ПОЛУФАБРИКАТЫ","МЯСНЫЕ ПОЛУФАБРИКАТЫ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ОПЛАТА УСЛУГ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","2.000 ШТ. Х 50.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",2.0d,50.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","0.500 ШТ. Х 200.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 WТ. X 100.00 ≡100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 99.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","НДС 10% = 9.09","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","НАС 5% ≡4.76","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("ВХОДНОЙ БИЛЕТ","ВХОДНОЙ БИЛЕТ",1.0d,100.0d,100.0d)}};
        yield return new object[]{0,new string[]{"КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ БИЛЕТ","1.000 ШТ. Х 100.00 =100.00","НДС НЕ ОБЛАГАЕТСЯ","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","РАСЧЕТОВ СПОРТ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","МЕСТО РАСЧЕТОВ СПОРТ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","МЕСТО СПОРТ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","ПРОИЗВОЛЬНАЯ СТРОКА","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 2 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","99.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НАС НЕ ОБЛАГАЕТСЯ","АВАНС","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{new ExpectedItem("Аванс","АВАНС",1.0d,100.0d,100.0d)}};
        yield return new object[]{1,new string[]{"КАССОВЫЙ","100.00 * 1 = 100.00","НДС НЕ ОБЛАГАЕТСЯ","АВАНС ПОЛНЫЙ","ИТОГ 100.00","БЕЗНАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"},new ExpectedItem[]{}};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(int mode,string[] lines,ExpectedItem[] expected)
    {
        var rows=lines.Select((s,i)=>R(B(s,y:i*30))).ToArray();
        var actual=mode==0?SinglePurchaseParser.ParseMultilinePurchase(rows):SinglePurchaseParser.ParseAdvancePayment(rows);
        Assert.Equal(expected.Length,actual.Count);
        for(int i=0;i<expected.Length;i++)
        {
            var a=actual[i];var e=expected[i];Assert.Equal(e.Name,a.Name);Assert.Equal(e.Raw,a.NameRaw);Assert.Equal(e.Quantity,a.Quantity);Assert.Equal(e.Price,a.Price);Assert.Equal(e.Total,a.Total);
        }
    }
    [Fact]
    public void WeakTicketNameIsConfirmedByRealParser()
    {
        string[] lines=["КАССОВЫЙ ЧЕК","ПРОДАЖА №1 СМЕНА №2","ВХОДНОЙ","1.000 ШТ. Х 100.00 =100.00","ИТОГ 100.00","НАЛИЧНЫМИ 100.00","РН ККТ:","ЗН ККТ:","ПРИХОД"];
        var rows=lines.Select((s,i)=>R(B(s,y:i*30))).ToArray();
        var weak=B("1 6илет",x:100,y:60,w:30,confidence:.55);
        var before=Assert.Single(SinglePurchaseParser.ParseMultilinePurchase(rows));
        var repaired=WeakNameRecovery.RecoverWeakPurchaseName(rows,[weak],SinglePurchaseParser.ParseMultilinePurchase);
        var after=Assert.Single(SinglePurchaseParser.ParseMultilinePurchase(repaired));
        Assert.Equal("ВХОДНОЙ",before.Name);Assert.Equal("Входной билет",after.Name);Assert.Equal("ВХОДНОЙ 1 6илет",after.NameRaw);Assert.Equal(before.Total,after.Total);Assert.Equal("ВХОДНОЙ",rows[2].Blocks[0].Text);
        Assert.Same(rows,WeakNameRecovery.RecoverWeakPurchaseName(rows,[weak,weak],SinglePurchaseParser.ParseMultilinePurchase));
    }
}
