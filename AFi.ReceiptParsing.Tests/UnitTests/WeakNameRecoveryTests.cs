using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class WeakNameRecoveryTests
{
    private static OcrBlock B(string t,double x,double y,double w=20,double h=10,double confidence=.9) =>
        new() { Text=t, Confidence=confidence, BoundingBox=[new(x,y),new(x+w,y),new(x+w,y+h),new(x,y+h)] };
    private static OcrRow R(params OcrBlock[] b) => new() { Blocks=b };
    private static ReceiptItem Item(string name,double total=60,double quantity=.6,double price=100) =>
        new(){Name=name,NameRaw=name,Quantity=quantity,Price=price,Total=total};
    private static OcrRow[] Product() => [R(B("ЧЕК/ПРИХОД",0,0)),R(B("ДО СКИДКИ ИТОГО",0,20)),R(B("1 КГ",50,40)),R(B("НДС 10% 0.6КГ 120.00 100.00 60.00",0,60)),R(B("ИТОГ 60.00",0,80)),R(B("БЕЗНАЛИЧНЫМИ 60.00 НАЛИЧНЫМИ 0.00",0,100))];
    private static IReadOnlyList<ReceiptItem> ProductParser(IReadOnlyList<OcrRow> rows) => [Item(rows[2].Blocks.Count==2?"ОГУРЦЫ":"Товар")];
    private static IReadOnlyList<OcrRow> Recover(OcrRow[] rows,OcrBlock[] weak,Func<IReadOnlyList<OcrRow>,IReadOnlyList<ReceiptItem>>? parser=null,bool found=true,double quantity=.6) =>
        WeakNameRecovery.RecoverWeakProductNames(rows,weak,_=>(found,quantity),_=>[120,100,60],parser??ProductParser);
    [Fact]
    public void ProductRequiresConfirmedFinancialFields()
    {
        var rows=Product();var weak=B("ОГУРЦЫ",25,40,22,10,.55);
        var result=Recover(rows,[weak]);Assert.Equal(2,result[2].Blocks.Count);Assert.True(result[2].Blocks[0].NameRecovered);
        Assert.Equal("ОГУРЦЫ",result[2].Blocks[0].Text);Assert.Single(rows[2].Blocks);Assert.False(weak.NameRecovered);
        Assert.NotSame(weak.BoundingBox,result[2].Blocks[0].BoundingBox);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)] [InlineData(7)] [InlineData(8)]
    public void RejectsUnconfirmedProducts(int mode)
    {
        var rows=Product();var weak=B("ОГУРЦЫ",25,40,22,10,.55);
        if(mode==0) rows[5]=R(B("БЕЗНАЛИЧНЫМИ 61.00 НАЛИЧНЫМИ 0.00",0,100));
        if(mode==1) weak=B("СКИДКА",25,40,22,10,.55);
        if(mode==2) weak=B("ОГУРЦЫ",25,55,22,10,.55);
        OcrBlock[] candidates=mode==3?[weak,B("МАНДАРИНЫ",25,40,22,10,.55)]:[weak];
        IReadOnlyList<ReceiptItem> Parser(IReadOnlyList<OcrRow> r)=>mode switch
        {4=>[Item(r[2].Blocks.Count==2?"ОГУРЦЫ":"Товар",r[2].Blocks.Count==2?61:60)],5=>[Item(r[2].Blocks.Count==2?"ОГУРЦЫ":"СЫР")],6=>[],_=>ProductParser(r)};
        var result=Recover(rows,candidates,Parser,found:mode!=7,quantity:mode==8?.7:.6);
        Assert.Same(rows[2],result[2]);
    }
    [Theory]
    [InlineData("БИЛЕТ",true)] [InlineData("1 6илет",true)] [InlineData("БАТОН",false)]
    public void PurchaseRequiresConfirmedContinuation(string text,bool expected)
    {
        OcrRow[] rows=[R(B("ВХОДНОЙ",0,20)),R(B("1 X 60.00",0,40))];var weak=B(text,22,20,20,10,.55);
        IReadOnlyList<ReceiptItem> Parser(IReadOnlyList<OcrRow> r)=>[Item(r[0].Blocks[0].Text)];
        var result=WeakNameRecovery.RecoverWeakPurchaseName(rows,[weak],Parser);
        Assert.Equal(expected?"Входной билет":"ВХОДНОЙ",result[0].Blocks[0].Text);
        Assert.Equal(expected?"ВХОДНОЙ "+text:null,result[0].Blocks[0].PurchaseNameRaw);
        Assert.Equal("ВХОДНОЙ",rows[0].Blocks[0].Text);
    }
    [Fact]
    public void PurchaseRejectsFailedReparse()
    {
        OcrRow[] rows=[R(B("ВХОДНОЙ",0,20)),R(B("1 X 60.00",0,40))];
        Assert.Same(rows,WeakNameRecovery.RecoverWeakPurchaseName(rows,[B("БИЛЕТ",22,20)],r=>ReferenceEquals(r,rows)?[Item("ВХОДНОЙ")]:[]));
    }
    private static OcrRow[] Fast(string name="ЭВЕРВЕСС КОЛА СТАНДАРТ 0.5")=>[R(B("РЕСТОРАН БУРГЕР",0,0)),R(B(name,0,20,100)),R(B("ИТОГ: 60.00",0,40)),R(B("РН ККТ",0,60)),R(B("ПРИХОД",0,80))];
    [Theory]
    [InlineData("ЭВЕРВЕСС КОЛА СТАНДАРТ 0.5","Вушня")]
    [InlineData("КУРИНЫЙ С","СЫРОМ")]
    [InlineData("(9WТ.)","НАГГЕТСЫ")]
    public void FastFoodRestoresKnownFragments(string line,string text)
    {
        var rows=Fast(line);var weak=B(text,102,20,20,10,.49);var result=WeakNameRecovery.RecoverFastFoodNames(rows,[weak]);
        Assert.Equal(2,result[1].Blocks.Count);Assert.Equal(text,result[1].Blocks[1].Text);Assert.Single(rows[1].Blocks);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void FastFoodRejectsUnconfirmedFragments(int mode)
    {
        var rows=Fast();if(mode==0) rows[3]=R(B("МАГАЗИН",0,60));if(mode==1) rows[4]=R(B("ОПЛАТА",0,80));
        if(mode==2) rows[2]=R(B("ИТОГ 0.00",0,40));
        var weak=B("ВИШНЯ",102,mode==3?35:20,20,10,mode==4?.44:.49);
        OcrBlock[] blocks=mode==5?[weak,B("ВУШНЯ",102,20,20,10,.49)]:[weak];
        Assert.Single(WeakNameRecovery.RecoverFastFoodNames(rows,blocks)[1].Blocks);
    }
    [Fact]
    public void FastFoodTotalRejectsAmbiguousValues()
    {
        Assert.Null(WeakNameRecovery.FindFastFoodTotal(["ИТОГ 10.00","ИТОГ 10.00"]));
        Assert.Equal(10.5m,WeakNameRecovery.FindFastFoodTotal(["ИТОГ: 10,50 ₽"])!.Value.Total);
    }
}
