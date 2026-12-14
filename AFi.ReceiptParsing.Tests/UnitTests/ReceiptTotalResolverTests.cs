using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptTotalResolverTests
{
    private static OcrBlock Block(string s,double? confirmed=null,DiscountConfirmation? discount=null)=>new()
    { Text=s, Confidence=1, BoundingBox=[new(0,0),new(10,0),new(10,10),new(0,10)],
      MarkerRecovered=confirmed.HasValue, ConfirmedTotal=confirmed, DiscountConfirmation=discount };
    private static OcrRow Row(params OcrBlock[] blocks)=>new(){Blocks=blocks};
    private static OcrRow[] Rows(string[] lines)=>lines.Select(s=>Row(Block(s))).ToArray();
    private static (double? Amount,string? Line) Find(params OcrRow[] rows)=>ReceiptTotalResolver.FindTotal(rows,(_,_)=>false,_=>false);
    public static IEnumerable<object?[]> Cases()
    {
        yield return new object?[]{new string[]{},null,null};
        yield return new object?[]{new string[]{"ИТОГ 12.34"},12.34d,"ИТОГ 12.34"};
        yield return new object?[]{new string[]{"ИТОГО: 12,3 ₽"},12.3d,"ИТОГО: 12,3 ₽"};
        yield return new object?[]{new string[]{"ИТОГ 0"},0.0d,"ИТОГ 0"};
        yield return new object?[]{new string[]{"ИТОГ 0","ИТОГ 12.34"},null,null};
        yield return new object?[]{new string[]{"ИТОГ -12.34"},null,null};
        yield return new object?[]{new string[]{"ИТОГ −12.34"},null,null};
        yield return new object?[]{new string[]{"ИТОГ 12.34 13.34"},null,null};
        yield return new object?[]{new string[]{"ИТОГ 12.34","ИТОГ 13.34"},null,null};
        yield return new object?[]{new string[]{"ИТОГ 12.34","ИТОГ 12.34"},12.34d,"ИТОГ 12.34"};
        yield return new object?[]{new string[]{"ИТОГ 12.34 12.34"},12.34d,"ИТОГ 12.34 12.34"};
        yield return new object?[]{new string[]{"ИТОГ:","129.99"},129.99d,"ИТОГ:"};
        yield return new object?[]{new string[]{"129.99","ИТОГ:"},129.99d,"ИТОГ:"};
        yield return new object?[]{new string[]{"129.99","ИТОГ:","130.99"},129.99d,"ИТОГ:"};
        yield return new object?[]{new string[]{"100.00","СЛУЖЕБНАЯ СТРОКА","ИТОГ"},100.0d,"ИТОГ"};
        yield return new object?[]{new string[]{"ИТОГ","СЛУЖЕБНАЯ СТРОКА","100.00"},100.0d,"ИТОГ"};
        yield return new object?[]{new string[]{"ИТОГ 1800"},1800.0d,"ИТОГ 1800"};
        yield return new object?[]{new string[]{"ИТОГ 50"},50.0d,"ИТОГ 50"};
        yield return new object?[]{new string[]{"ИТОГ","1800"},1800.0d,"ИТОГ"};
        yield return new object?[]{new string[]{"ИТОГ","50"},null,null};
        yield return new object?[]{new string[]{"ИТОГ КОМИССИЯ 15.00"},null,null};
        yield return new object?[]{new string[]{"ИТОГ БОНУСЫ 15.00"},null,null};
        yield return new object?[]{new string[]{"ИТОГ БЕЗ СКИДОК 136.99","ИТОГ 129.99"},129.99d,"ИТОГ 129.99"};
        yield return new object?[]{new string[]{"ЦЕНА СО СКИДКОЙ ИТОГ"},null,null};
        yield return new object?[]{new string[]{"ИТОГ 50.00","НДС 12.34"},50.0d,"ИТОГ 50.00"};
        yield return new object?[]{new string[]{"ИТОГ 50.00","БЕЗНАЛИЧНЫМИ 40.00"},50.0d,"ИТОГ 50.00"};
        yield return new object?[]{new string[]{"ИТОГ 20.00 РУБ."},20.0d,"ИТОГ 20.00 РУБ."};
        yield return new object?[]{new string[]{"МТОГ 735.00"},735.0d,"МТОГ 735.00"};
        yield return new object?[]{new string[]{"НТОГ 735.00"},735.0d,"НТОГ 735.00"};
        yield return new object?[]{new string[]{"СУММА ПЕРЕВОДА 500.00 RUB"},500.0d,"СУММА ПЕРЕВОДА 500.00 RUB"};
        yield return new object?[]{new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА","500.00","ОДОБРЕНО"},500.0d,"СУММА"};
        yield return new object?[]{new string[]{"ТЕРМИНАЛ: 123","ОПЛАТА","СУММА 500.00","НЕ ОДОБРЕНО"},500.0d,"СУММА 500.00"};
        yield return new object?[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},500.0d,"ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"};
        yield return new object?[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 400.00"},null,null};
        yield return new object?[]{new string[]{"НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00","НАЛИЧНЫМИ 0.00"},null,null};
        yield return new object?[]{new string[]{"ИТОГ 1.00 1.0"},1.0d,"ИТОГ 1.00 1.0"};
        yield return new object?[]{new string[]{"ИТОГ:","-129.99"},null,null};
        yield return new object?[]{new string[]{"ИТОГ=","129.99"},129.99d,"ИТОГ="};
        yield return new object?[]{new string[]{"  ИТОГ 12.34  "},12.34d,"  ИТОГ 12.34  "};
    }
    [Theory,MemberData(nameof(Cases))]
    public void MatchesPython(string[] lines,double? amount,string? source)=>Assert.Equal((amount,source),Find(Rows(lines)));
    [Fact] public void TaxMergedUsesIndependentPayment()
    {
        var rows=new[]{Row(Block("ИТОГ"),Block("129.99"),Block("НАЛОГИ НДС 23.00")),Row(Block("ОПЛАТА: БЕЗНАЛИЧНЫМИ 129.99"))};
        Assert.Equal(((double?)129.99,"ИТОГ 129.99 НАЛОГИ НДС 23.00"),Find(rows));
        rows[1]=Row(Block("ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00")); Assert.Equal(((double?)null,(string?)null),Find(rows));
    }
    [Fact] public void ConfirmedMarkerKeepsSource()
    {
        Assert.Equal(((double?)129.99,"ИТОГ: 129.90"),Find(Row(Block("ИТОГ:",129.99),Block("129.90"))));
    }
    [Fact] public void DiscountHasPriorityButNotOverInvalidExplicitTotals()
    {
        var d=new DiscountConfirmation(new ReceiptItem{Name="Товар",NameRaw="Товар",Quantity=1,Price=129.99,Total=129.99},"ИТОГ");
        var start=Row(Block("КАССОВЫЙ ЧЕК",discount:d));
        Assert.Equal(((double?)129.99,"ИТОГ (подтверждён скидкой)"),Find(start,Row(Block("ИТОГ 129.90"))));
        Assert.Equal(((double?)0,"ИТОГ 0"),Find(start,Row(Block("ИТОГ 0"))));
        Assert.Equal(((double?)null,(string?)null),Find(start,Row(Block("ИТОГ -129.99"))));
        Assert.Equal(((double?)null,(string?)null),Find(start,Row(Block("ИТОГ 129.99")),Row(Block("ИТОГ 130.00"))));
        Assert.Equal(((double?)null,(string?)null),Find(start,Row(Block("ИТОГ 129.99 130.00"))));
    }
    [Fact] public void HyphenNeedsSpecialFormatConfirmation()
    {
        var rows=Rows(["ИТОГ -12.34"]);
        Assert.Equal(((double?)12.34,"ИТОГ -12.34"),ReceiptTotalResolver.FindTotal(rows,(_,a)=>a==12.34m,_=>throw new Exception("Unexpected tax call")));
        Assert.Equal(((double?)null,(string?)null),ReceiptTotalResolver.FindTotal(rows,(_,_)=>false,_=>true));
        Assert.Equal(((double?)12.34,"ИТОГО К ОПЛАТЕ -12.34"),ReceiptTotalResolver.FindTotal(Rows(["ИТОГО К ОПЛАТЕ -12.34"]),(_,_)=>false,_=>true));
    }
    [Fact] public void OverflowFailsClosed() => Assert.Equal(((double?)null,(string?)null),Find(Rows(["ИТОГ 99999999999999999999999999999999999999"])));
    [Fact] public void DependenciesAreMandatory()
    {
        Assert.Throws<ArgumentNullException>(()=>ReceiptTotalResolver.FindTotal([],null!,_=>false));
        Assert.Throws<ArgumentNullException>(()=>ReceiptTotalResolver.FindTotal([],(_,_)=>false,null!));
    }
}
