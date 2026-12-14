using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class RowPreparationTests
{
    private static OcrBlock B(string t,double x,double y,double confidence=.9)=>new(){Text=t,Confidence=confidence,BoundingBox=[new(x,y),new(x+10,y),new(x+10,y+10),new(x,y+10)]};
    private static OcrRow R(params OcrBlock[] b)=>new(){Blocks=b};
    private static ReceiptItem Item(string name="МОЛОКО",double total=100)=>new(){Name=name,NameRaw=name,Quantity=1,Price=100,Total=total};
    private static OcrBlock[] Product(double y,string name="МОЛОКО",double qx=30)=>[B(name,0,y),B("1 ШТ X",qx,y),B("100.00",60,y),B("100.00",90,y)];
    [Fact]
    public void SeparatesTwoProductsOnlyAfterBothAreConfirmed()
    {
        var row=R(Product(10).Concat(Product(20,"БАТОН")).ToArray());
        int calls=0;var result=MergedRowSplitter.SplitProductRow(row,_=>{calls++;return Item();});
        Assert.Equal(2,calls);Assert.Equal(2,result.Count);Assert.Equal("МОЛОКО",result[0].Blocks[0].Text);Assert.Equal("БАТОН",result[1].Blocks[0].Text);Assert.Equal(8,row.Blocks.Count);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void RejectsUnconfirmedOrAmbiguousSplit(int mode)
    {
        var a=Product(10);var b=Product(mode==3?17:20,"БАТОН",mode==4?46:30);
        if(mode==5)b[0]=B("БАТОН",0,15);
        var row=R(a.Concat(b).ToArray());int calls=0;
        var result=MergedRowSplitter.SplitProductRow(row,_=>{calls++;return mode switch{0 when calls==2=>null,1=>Item("Товар"),2=>Item(total:99),_=>Item()};});
        Assert.Same(row,Assert.Single(result));
    }
    [Fact]
    public void SplitsFinalTotalWithoutTreatingItAsProduct()
    {
        var row=R(Product(10).Concat(new[]{B("ИТОГ:",0,20),B("100.00",90,20)}).ToArray());int calls=0;
        var result=MergedRowSplitter.SplitProductRow(row,_=>{calls++;return Item();});Assert.Equal(2,result.Count);Assert.Equal(1,calls);Assert.Equal("ИТОГ:",result[1].Blocks[0].Text);
    }
    [Fact]
    public void HeaderExpandsQuantityPriceWithLogicalCoordinate()
    {
        var row=R(B("НАИМЕНОВАНИЕ",0,10),B("КОЛ-ВО",30,10),B("ЦЕНА",60,10),B("СТОИМОСТЬ",90,10),B("МОЛОКО",0,20),B("1 ШТ X 100.00",30,20),B("100.00",90,20));
        var result=MergedRowSplitter.SplitHeaderProductRow(row,_=>Item());Assert.Equal(2,result.Count);
        Assert.Equal(new[]{"МОЛОКО","1 ШТ X","100.00","100.00"},result[1].Blocks.Select(b=>b.Text));
        Assert.Equal(31d,MergedRowSplitter.X(result[1].Blocks[2]));Assert.Equal(30d,result[1].Blocks[2].BoundingBox[0].X);Assert.Equal("1 ШТ X 100.00",row.Blocks[5].Text);
    }
    [Fact]
    public void DoesNotSplitOutsideProductZone()
    {
        var row=R(Product(10).Concat(Product(20,"БАТОН")).ToArray());var total=R(B("ИТОГ 100.00",0,40));var header=R(B("НАИМЕНОВАНИЕ",0,0));
        var result=MergedRowSplitter.SplitMergedProductRows([row,header,total,row],_=>throw new InvalidOperationException());Assert.Equal(4,result.Count);Assert.Same(row,result[0]);Assert.Same(row,result[^1]);
    }
    [Fact]
    public void PreparationInvokesDependentStepsInPythonOrder()
    {
        var calls=new List<string>();var blocks=new[]{B("КАССОВЫЙ ЧЕК",0,0),B("ПРИХОД",0,30)};
        var d=new RowPreparationDependencies(_=>throw new InvalidOperationException(),_=>throw new InvalidOperationException(),_=>throw new InvalidOperationException(),_=>throw new InvalidOperationException(),(_,_)=>throw new InvalidOperationException(),_=>{calls.Add("purchase");return [];},_=>{calls.Add("classify");return ReceiptType.Form;},_=>{calls.Add("discount");return new DiscountConfirmation(Item(),"ИТОГ");},_=>{calls.Add("form");return [Item()];});
        var result=RowPreparationPipeline.Prepare(blocks,d);
        Assert.Equal(new[]{"purchase","classify","discount","classify","form"},calls);Assert.NotNull(result[0].Blocks[0].DiscountConfirmation);Assert.Single(result[0].Blocks[0].OrderFormItems!);Assert.Null(blocks[0].DiscountConfirmation);
    }
    [Fact]
    public void PrefixDiscardsUntrustedMetadataAndInvalidThreshold()
    {
        var b=B("ИТОГ",0,0,.55).CopyForProcessing(logicalX:999,discountConfirmation:new DiscountConfirmation(Item(),"fake"));
        Assert.Empty(RowPreparationPipeline.PreparePrefix([b],_=>null));Assert.Empty(RowPreparationPipeline.PreparePrefix([B("МОЛОКО",0,0)],_=>null,double.NaN));
        Assert.Throws<ArgumentNullException>(()=>RowPreparationPipeline.PreparePrefix([b],null!));
    }
}
