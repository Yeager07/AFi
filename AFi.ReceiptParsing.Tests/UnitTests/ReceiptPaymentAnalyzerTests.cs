using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;
namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class ReceiptPaymentAnalyzerTests
{
    private static OcrRow[] Rows(string[] lines)=>lines.Select(s=>new OcrRow{Blocks=[new OcrBlock{Text=s,Confidence=1,BoundingBox=[new(0,0),new(10,0),new(10,10),new(0,10)]}]}).ToArray();
    [Theory]
    [InlineData("500.00",500.0d)]
    [InlineData("500,00",500.0d)]
    [InlineData("500.00 RUB",500.0d)]
    [InlineData("500,00 РУБ.",500.0d)]
    [InlineData("500.00 P",500.0d)]
    [InlineData("500.00 Р.",500.0d)]
    [InlineData("500.00 ₽",500.0d)]
    [InlineData("1 500.00",1500.0d)]
    [InlineData("1 500,00",1500.0d)]
    [InlineData("1 500.00",1500.0d)]
    [InlineData("1 50.00",null)]
    [InlineData("0.00",null)]
    [InlineData("-500.00",null)]
    [InlineData("500",null)]
    [InlineData("500.0",null)]
    [InlineData("КОМИССИЯ 500.00",null)]
    [InlineData("НДС 500.00",null)]
    [InlineData("500.00 600.00",null)]
    [InlineData("1O0.00",100.0d)]
    [InlineData("٠١٢.٣٤",12.34d)]
    [InlineData("  12.34  ",12.34d)]
    [InlineData("500.00 USD",null)]
    [InlineData("500.00 руб",500.0d)]
    [InlineData("500.00 p.",500.0d)]
    public void Amount(string text,double? expected)=>Assert.Equal(expected,ReceiptPaymentAnalyzer.PaymentAmount(text));
    public static IEnumerable<object?[]> FindCases()
    {
        yield return new object?[]{ReceiptType.Transfer,new string[]{"СУММА ПЕРЕВОДА 500.00 RUB"},500.0d,"СУММА ПЕРЕВОДА 500.00 RUB"};
        yield return new object?[]{ReceiptType.Transfer,new string[]{"СУММА ПЕРЕВОДА","500.00"},500.0d,"СУММА ПЕРЕВОДА"};
        yield return new object?[]{ReceiptType.Transfer,new string[]{"500.00","СУММА ПЕРЕВОДА"},null,null};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"500.00","СУММА"},500.0d,"СУММА"};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"СУММА","500.00"},500.0d,"СУММА"};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"500.00","СУММА","600.00"},null,null};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"500.00","СУММА","500.00"},500.0d,"СУММА"};
        yield return new object?[]{ReceiptType.Transfer,new string[]{"СУММА ПЕРЕВОДА 500.00","СУММА ПЕРЕВОДА 600.00"},null,null};
        yield return new object?[]{ReceiptType.Transfer,new string[]{"СУММА ПЕРЕВОДА 500.00","СУММА ПЕРЕВОДА 500.00"},500.0d,"СУММА ПЕРЕВОДА 500.00"};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"КОМИССИЯ","500.00","СУММА"},null,null};
        yield return new object?[]{ReceiptType.Terminal,new string[]{"СУММА 500.00","НЕ ОДОБРЕНО"},500.0d,"СУММА 500.00"};
        yield return new object?[]{ReceiptType.Transfer,new string[]{"СУММА ПЕРЕВОДА","КОМИССИЯ 500.00"},null,null};
    }
    [Theory,MemberData(nameof(FindCases))]
    public void Find(ReceiptType type,string[] lines,double? amount,string? line)=>Assert.Equal((amount,line),ReceiptPaymentAnalyzer.FindPaymentTotal(Rows(lines),type));
    public static IEnumerable<object?[]> ProductCases()
    {
        yield return new object?[]{new string[]{"500.00","НАЛОГИ НДС","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},500.0d,"ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00",0};
        yield return new object?[]{new string[]{"500.00","НАЛОГИ","СГЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},500.0d,"СГЛАТА: БЕЗНАЛИЧНЫМИ 500.00",0};
        yield return new object?[]{new string[]{"500.00","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 600.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00","НАЛИЧНЫМИ 0.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","A","B","C","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","A","B","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00"},500.0d,"ОПЛАТА: БЕЗНАЛИЧНЫМИ 500.00",0};
        yield return new object?[]{new string[]{"0.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 0.00"},null,null,null};
        yield return new object?[]{new string[]{"500.00","НАЛОГИ","ОПЛАТА: БЕЗНАЛИЧНЫМИ 500,00"},500.0d,"ОПЛАТА: БЕЗНАЛИЧНЫМИ 500,00",0};
    }
    [Theory,MemberData(nameof(ProductCases))]
    public void Product(string[] lines,double? amount,string? line,int? index)=>Assert.Equal((amount,line,index),ReceiptPaymentAnalyzer.ConfirmedProductPayment(Rows(lines)));
    public static IEnumerable<object[]> ConflictCases()
    {
        yield return new object[]{new string[]{},500.0d,false,true};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ 500.00"},500.0d,false,true};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ 400.00"},500.0d,true,false};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 100.00","БЕЗНАЛИЧНЫМИ 400.00"},500.0d,false,true};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 100.00","БЕЗНАЛИЧНЫМИ 400.00"},600.0d,true,false};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 500.00","НАЛИЧНЫМИ 500.00"},500.0d,true,false};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ","500.00"},500.0d,false,true};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ -500.00"},500.0d,true,false};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ −500.00"},500.0d,true,false};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 500.00","СДАЧА 100.00"},500.0d,false,true};
        yield return new object[]{new string[]{"ПОЛУЧЕНО 600.00","СДАЧА 100.00"},500.0d,false,true};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 0.00","БЕЗНАЛИЧНЫМИ 500.00"},500.0d,false,true};
        yield return new object[]{new string[]{"ОПЛАТА: БЕЗНАЛИЧНЫМИ 500,00"},500.0d,false,true};
        yield return new object[]{new string[]{"НАЛИЧНЫМИ 0.00"},0.0d,false,false};
        yield return new object[]{new string[]{"БЕЗНАЛИЧНЫМИ 500.00","БЕЗНАЛИЧНЫМИ 0.00"},500.0d,true,false};
    }
    [Theory,MemberData(nameof(ConflictCases))]
    public void Conflict(string[] lines,double total,bool conflict,bool fallback)
    {
        Assert.Equal(conflict,ReceiptPaymentAnalyzer.RetailPaymentConflict(Rows(lines),total,_=>false));
        Assert.Equal(fallback,ReceiptPaymentAnalyzer.FallbackFinanciallyConfirmed(Rows(lines),total,_=>false));
    }
    [Fact] public void AsciiHyphenRequiresConfirmation()
    {
        Assert.False(ReceiptPaymentAnalyzer.RetailPaymentConflict(Rows(["БЕЗНАЛИЧНЫМИ -500.00"]),500,_=>true));
        Assert.True(ReceiptPaymentAnalyzer.RetailPaymentConflict(Rows(["БЕЗНАЛИЧНЫМИ −500.00"]),500,_=>true));
    }
    public static IEnumerable<object[]> RejectionCases()
    {
        yield return new object[]{ReceiptType.Products,new string[]{"ВОЗВРАТ ПРИХОДА"},true};
        yield return new object[]{ReceiptType.Products,new string[]{"КАССОВЫЙ ЧЕК / ВОЗВРАТ ПРИХОДА"},true};
        yield return new object[]{ReceiptType.Products,new string[]{"ВОЗВРАТ ТАРЫ"},false};
        yield return new object[]{ReceiptType.Products,new string[]{"НЕ ОДОБРЕНО"},true};
        yield return new object[]{ReceiptType.Terminal,new string[]{"НЕ ОДОБРЕНО"},true};
        yield return new object[]{ReceiptType.Terminal,new string[]{"ОДОБРЕНО"},false};
        yield return new object[]{ReceiptType.Transfer,new string[]{"ОПЕРАЦИЯ НЕ ВЫПОЛНЕНА"},true};
        yield return new object[]{ReceiptType.Tickets,new string[]{"ОТМЕНА"},true};
        yield return new object[]{ReceiptType.Form,new string[]{"ОПЛАЧЕН"},false};
        yield return new object[]{ReceiptType.Form,new string[]{"ОПЛАЧН"},false};
        yield return new object[]{ReceiptType.Form,new string[]{"СОСТОЯНИЕ: ОПЛАЧЕН"},false};
        yield return new object[]{ReceiptType.Form,new string[]{"НЕ ОПЛАЧЕН"},true};
        yield return new object[]{ReceiptType.Form,new string[]{"НЕ","ОПЛАЧЕН"},true};
        yield return new object[]{ReceiptType.Form,new string[]{"ТОВАРЫ","ОПЛАЧЕН"},true};
        yield return new object[]{ReceiptType.Form,new string[]{"ОПЛАЧЕН","ТОВАРЫ","НЕ ОПЛАЧЕН"},false};
        yield return new object[]{ReceiptType.Form,new string[]{},true};
        yield return new object[]{ReceiptType.Products,new string[]{"МОЛОКО"},false};
    }
    [Theory,MemberData(nameof(RejectionCases))]
    public void Rejected(ReceiptType type,string[] lines,bool expected)=>Assert.Equal(expected,ReceiptPaymentAnalyzer.HasRejectedOperation(Rows(lines),type));
}
