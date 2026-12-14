using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class DiscountTotalRecoveryTests
{
    private static OcrBlock B(string text,double x,double y,double confidence=.95,double width=35)=>new()
    {Text=text,Confidence=confidence,BoundingBox=[new(x,y),new(x+width,y),new(x+width,y+20),new(x,y+20)]};
    private static OcrBlock[] Example(string net="129.99",string payment="129.99",string discount="7.00",string qty="1 ШТ")=>
    [B("ПРИХОД",0,0),B("РН ККТ 123456789012",0,25),B("ЦЕНА",0,50),B("ЦЕНА СО СКИДКОЙ",100,50),B("КОЛ-ВО",200,50),B("ИТОГ",300,50),
     B("1234 МОЛОКО",0,65),B("136.99",0,85),B("129.99",100,85),B(qty,200,85,.52),B("129.99",300,85),
     B("ИТОГ БЕЗ СКИДОК",0,120),B("136.99",300,120),B("СКИДКА",0,150),B(discount,300,150),
     B("МТОF",0,180,.59),B(net,300,180),B("БЕЗНАЛИЧЫМИ",0,210),B(payment,300,210)];
    [Theory]
    [InlineData("129.99","129.99",true)]
    [InlineData("129.90","129.99",true)]
    [InlineData("129.99","125.99",true)]
    [InlineData("129.90","125.99",true)]
    [InlineData("125.99","125.99",false)]
    [InlineData("125.90","129.99",false)]
    [InlineData("29.99","129.99",false)]
    [InlineData("0.00","129.99",false)]
    public void IndependentAmounts(string net,string pay,bool accepted)
    {
        var result=DiscountTotalRecovery.RecoverDiscountTotal(Example(net,pay));
        Assert.Equal(accepted,result is not null);
        if(result is null)return;
        Assert.Equal(129.99,result.Item.Total);Assert.Equal(1d,result.Item.Quantity);Assert.Equal("МОЛОКО",result.Item.Name);
        Assert.Equal(136.99,result.Item.AdditionalFields!["price_before_discount"].GetDouble());
        Assert.Equal(7d,result.Item.AdditionalFields["discount"].GetDouble());
        Assert.Equal(net!="129.99",result.Item.AdditionalFields.ContainsKey("receipt_total_raw"));
        Assert.Equal(pay!="129.99",result.Item.AdditionalFields.ContainsKey("payment_raw"));
        Assert.Equal("МТОF",result.Source);
    }
    [Theory]
    [InlineData("ВОЗВРАТ")][InlineData("ОТМЕНА")][InlineData("НАЛИЧНЫМИ")][InlineData("СДАЧА")][InlineData("ОПЛАТА БОНУС")]
    public void RejectsConflictingContext(string text)=>Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(Example().Append(B(text,0,240)).ToArray()));
    [Fact] public void RejectsWrongDiscount()=>Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(Example(discount:"6.00")));
    [Fact] public void RejectsWrongQuantity()=>Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(Example(qty:"2 ШТ")));
    [Fact] public void RejectsUnexplainedAmount()=>Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(Example().Append(B("5.00",250,105)).ToArray()));
    [Fact] public void RejectsDuplicatePayment()=>Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(Example().Append(B("БЕЗНАЛИЧЫМИ",0,245)).ToArray()));
    [Fact] public void ConfirmationMustBeUnique()
    {
        var blocks=Example();var c=DiscountTotalRecovery.RecoverDiscountTotal(blocks)!;Assert.NotNull(c);
        var b=blocks[0].CopyForProcessing(discountConfirmation:c);
        Assert.Empty(DiscountTotalRecovery.ParseDiscountProducts([new OcrRow{Blocks=blocks}]));
        var item=Assert.Single(DiscountTotalRecovery.ParseDiscountProducts([new OcrRow{Blocks=[b]}]));
        Assert.Equal(129.99,item.Total);Assert.NotSame(c.Item,item);Assert.NotSame(c.Item.AdditionalFields,item.AdditionalFields);
        Assert.Empty(DiscountTotalRecovery.ParseDiscountProducts([new OcrRow{Blocks=[b,b]}]));
        Assert.Null(blocks[0].DiscountConfirmation);
    }
    [Theory]
    [InlineData("ИТОГ 129.99",true)][InlineData("ИТОГ БЕЗ СКИДОК 136.99",false)][InlineData("ИТОГ НДС 22.00",false)]
    [InlineData("ЦЕНА СО СКИДКОЙ ИТОГ",false)][InlineData("ИТОГ КОМИССИЯ 7.00",false)][InlineData("ИТОГ БОНУСЫ 7.00",false)]
    public void TotalMarkers(string line,bool expected)=>Assert.Equal(expected,TotalRowRecovery.IsTotalRow(line));
    [Fact] public void TaxMergedNeedsSeparatePayment()
    {
        OcrRow total=new(){Blocks=[B("ИТОГ",0,0),B("129.99 НАЛОГИ НДС 23.00",100,0)]};
        OcrRow pay=new(){Blocks=[B("ОПЛАТА: БЕЗНАЛИЧНЫМИ 129.99",0,40)]};
        Assert.Null(TotalRowRecovery.RecoverTaxMergedTotal([total]).Amount);
        Assert.Equal(129.99,TotalRowRecovery.RecoverTaxMergedTotal([total,pay]).Amount);
        OcrRow other=new(){Blocks=[B("ОПЛАТА: БЕЗНАЛИЧНЫМИ 23.00",0,80)]};
        Assert.Null(TotalRowRecovery.RecoverTaxMergedTotal([total,pay,other]).Amount);
    }
}
