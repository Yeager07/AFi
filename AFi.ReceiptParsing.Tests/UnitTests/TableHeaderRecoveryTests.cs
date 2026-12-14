using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class TableHeaderRecoveryTests
{
    private static OcrBlock B(string t,double x,double y,double w=20,double h=10,double confidence=.9) =>
        new() { Text=t, Confidence=confidence, BoundingBox=[new(x,y),new(x+w,y),new(x+w,y+h),new(x,y+h)] };
    private static OcrRow R(params OcrBlock[] b) => new() { Blocks=b };
    private static OcrRow[] Discount(string context="ЧЕК/ПРИХОД") =>
        [R(B(context,0,0)),R(B("ЦЕНА ДО СКИДКИ",0,20,60),B("СКИДКА",65,20,25)),R(B("ИТОГО",190,25))];
    private static OcrRow[] Standard(bool quantity=false) =>
        [R(B("КАССОВЫЙ ЧЕК ПРИХОД",0,0)),R(B("НАИМЕНОВАНИЕ",0,20),B("НДС",30,20),
            B(quantity?"ЦЕНА":"КОЛ-ВО",100,20), B(quantity?"СТОИМОСТЬ":"ЦЕНА",140,20))];

    [Theory]
    [InlineData("ЦЕНА")]
    [InlineData("UЕНА")]
    public void RestoresDiscountPrice(string text)
    {
        var rows=Discount(); var weak=B(text,100,23,20,10,.55);
        var result=TableHeaderRecovery.RepairDiscountHeaderBlocks(rows,[weak]);
        Assert.Equal(3,result[1].Blocks.Count); var restored=result[1].Blocks[2];
        Assert.Equal("ЦЕНА",restored.Text); Assert.Equal(text,restored.TextRaw); Assert.True(restored.HeaderRecovered);
        Assert.Equal(2,rows[1].Blocks.Count); Assert.False(weak.HeaderRecovered); Assert.NotSame(weak.BoundingBox,restored.BoundingBox);
    }
    [Fact]
    public void RestoresQuantityAndPriceInSpatialOrder()
    {
        var result=TableHeaderRecovery.RepairDiscountHeaderBlocks(Discount(),[B("ЦЕНА",140,23),B("КОП-В0",100,23)]);
        Assert.Equal(new[]{"ЦЕНА ДО СКИДКИ","СКИДКА","КОЛ-ВО","ЦЕНА"},result[1].Blocks.Select(b=>b.Text));
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void RejectsDiscountWithoutUniqueGeometricEvidence(int mode)
    {
        var rows=Discount(mode==0?"МАГАЗИН":"ЧЕК/ПРИХОД");
        OcrBlock[] weak=mode switch {1=>[B("ЦЕНА",100,23),B("ЦЕНА",140,23)],2=>[B("ЦЕНА",80,23)],3=>[B("ЦЕНА",100,60)],4=>[B("КОЛ-ВО",100,23)],_=>[B("ЦЕНА",100,23)]};
        Assert.Same(rows[1],TableHeaderRecovery.RepairDiscountHeaderBlocks(rows,weak)[1]);
    }
    [Theory]
    [InlineData("СТОММО1В")] [InlineData("СТОММО1Ь")] [InlineData("СТОИМОСТЬ")]
    public void FindsStandardCostCandidate(string text)
    {
        var rows=Standard(); var weak=B(text,165,20,20,10,.55);
        var candidate=TableHeaderRecovery.FindStandardTableHeader(rows,[weak]);
        Assert.True(candidate.HasValue); Assert.Equal(1,candidate.Value.RowIndex); Assert.Same(weak,candidate.Value.Block);
        Assert.Equal(4,rows[1].Blocks.Count); Assert.False(weak.HeaderRecovered);
    }
    [Fact]
    public void FindsStandardQuantityCandidate()
    {
        var weak=B("КОЛ-ВО",60,20,20,10,.55);
        Assert.Same(weak,TableHeaderRecovery.FindStandardTableHeader(Standard(true),[weak])!.Value.Block);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void RejectsStandardAmbiguityAndGeometry(int mode)
    {
        var rows=Standard(); if(mode==0) rows[0]=R(B("МАГАЗИН",0,0));
        OcrBlock[] weak=mode switch {1=>[B("СТОИМОСТЬ",165,20),B("СТОММО1Ь",170,20)],2=>[B("СТОИМОСТЬ",200,20)],3=>[B("СТОИМОСТЬ",165,35)],4=>[B("СТОИМОСТЬ",165,20,20,20)],_=>[B("СТОИМОСТЬ",165,20)]};
        Assert.Null(TableHeaderRecovery.FindStandardTableHeader(rows,weak));
    }
}
