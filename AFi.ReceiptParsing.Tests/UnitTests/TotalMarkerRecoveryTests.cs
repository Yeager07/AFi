using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class TotalMarkerRecoveryTests
{
    private static OcrBlock B(string text, double y, double x=10, double w=100, double confidence=.95) => new()
    { Text=text, Confidence=confidence, BoundingBox=[new(x,y),new(x+w,y),new(x+w,y+20),new(x,y+20)] };
    private static OcrBlock[] Fiscal() => [B("КАССОВЫЙ ЧЕК",0), B("ИТ0Г:..",60,confidence:.57), B("89.99",60,400),
        B("НАЛОГИ НДС",90), B("ОПЛАТА: БЕЗНАЛИЧНЫМИ",120,w:300), B("89.99",120,400)];
    private static OcrBlock[] Retail() => [B("ПРИХОД",0), B("ККТ 123456789012",30), B("НАИМЕНОВАНИЕ",60),
        B("ИТО",100,confidence:.55), B("89,99 ₽",100,400), B("БЕЗНАЛИЧНЫМИ",130,w:200), B("89.99 RUB",130,400)];
    private static OcrBlock[] Ticket() => [B("ПРИХОД",0), B("ККТ 123456789012",30), B("1. БИЛЕТ",60),
        B("2 X 800.00",90), B("1600.00",90,400), B("ИТОГ",140,confidence:.55), B("1600.00",140,400),
        B("ПРЕДВАРИТЕЛЬНАЯ ОПЛАТА (АВАНС)",170,w:300), B("1600.00",170,400)];
    private static OcrBlock[] Recovered(IEnumerable<OcrBlock> blocks) => RowGrouper.GroupWithTotalRecovery(blocks)
        .SelectMany(r=>r.Blocks).Where(b=>b.MarkerRecovered).ToArray();

    [Fact]
    public void FiscalMarkerPreservesRawTextAndInput()
    {
        var input=Fiscal(); var b=Assert.Single(Recovered(input));
        Assert.Equal("ИТОГ:",b.Text); Assert.Equal("ИТ0Г:..",b.TextRaw); Assert.Null(b.ConfirmedTotal);
        Assert.Equal(.57,b.Confidence); Assert.Equal("ИТ0Г:..",input[1].Text);
        Assert.False(input[1].MarkerRecovered); Assert.NotSame(input[1].BoundingBox,b.BoundingBox);
        Assert.DoesNotContain(RowGrouper.GroupBase(input).SelectMany(r=>r.Blocks),item=>item.MarkerRecovered || item.Text=="ИТ0Г:..");
    }
    [Fact]
    public void RetailMarkerConfirmsPrintedTotal()
    {
        var b=Assert.Single(Recovered(Retail())); Assert.Equal("ИТО",b.TextRaw); Assert.Equal(89.99,b.ConfirmedTotal!.Value);
    }
    [Fact]
    public void TicketChecksAllCalculations()
    {
        var b=Assert.Single(Recovered(Ticket())); Assert.Equal(1600d,b.ConfirmedTotal!.Value);
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void FiscalRejectsMissingEvidence(int index) => Assert.Empty(Recovered(Fiscal().Where((b,i)=>i!=index)));
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)] [InlineData(6)]
    public void RetailRejectsMissingEvidence(int index) => Assert.Empty(Recovered(Retail().Where((b,i)=>i!=index)));
    [Theory]
    [InlineData("НАЛИЧНЫМИ")] [InlineData("СДАЧА")] [InlineData("ВОЗВРАТ")] [InlineData("ОТМЕНА")] [InlineData("КОМИССИЯ")]
    public void RetailRejectsConflictingOperation(string text) => Assert.Empty(Recovered(Retail().Append(B(text,210))));
    [Fact] public void FiscalRejectsMismatchedAmount() { var b=Fiscal(); b[5]=B("90.00",120,400); Assert.Empty(Recovered(b)); }
    [Fact] public void RetailRejectsMismatchedAmount() { var b=Retail(); b[6]=B("90.00",130,400); Assert.Empty(Recovered(b)); }
    [Fact] public void TicketRejectsIncorrectCalculation() { var b=Ticket(); b[3]=B("2 X 799.00",90); Assert.Empty(Recovered(b)); }
    [Fact] public void TicketRejectsFractionalQuantity() { var b=Ticket(); b[3]=B("0.5 X 3200.00",90); Assert.Empty(Recovered(b)); }
    [Fact] public void FiscalRejectsDuplicatePayment() => Assert.Empty(Recovered(Fiscal().Append(B("ОПЛАТА: БЕЗНАЛИЧНЫМИ",180,w:300))));
    [Fact] public void RetailRejectsDuplicateMarker() => Assert.Empty(Recovered(Retail().Append(B("ИТОГ",100,confidence:.55))));
    [Fact] public void RetailRejectsSameAmountBlockForBothLabels()
    {
        var b=Retail(); b[5]=B("БЕЗНАЛИЧНЫМИ",110,w:200);
        Assert.Empty(Recovered(b.Where((_,i)=>i!=6)));
    }
    [Fact] public void RetailRejectsLowConfidence() { var b=Retail(); b[3]=B("ИТО",100,confidence:.49); Assert.Empty(Recovered(b)); }
    [Fact] public void RetailAcceptsConfidenceBoundary() { var b=Retail(); b[3]=B("ИТО",100,confidence:.5); Assert.Single(Recovered(b)); }
    [Fact] public void RetailRejectsHeaderBelowMarker() { var b=Retail(); b[2]=B("НАИМЕНОВАНИЕ",180); Assert.Empty(Recovered(b)); }
    [Theory]
    [InlineData("НАИМЕНОВАНИЕ",true)] [InlineData("ЦЕНА СТОИМОСТЬ",true)]
    [InlineData("НАИМЕНОВАННЕ ЦЕНА СТОИМОСТЬ",true)] [InlineData("НАИМЕНОВАННЕ ЦЕНА СТОИМОСТЬ ТОВАР",false)]
    [InlineData("ЦЕНА 123 СТОИМОСТЬ",false)] [InlineData("МОЛОКО",false)]
    public void ProductHeaderParity(string text,bool expected) => Assert.Equal(expected,TotalMarkerRecovery.IsProductZoneHeader(text));
}
