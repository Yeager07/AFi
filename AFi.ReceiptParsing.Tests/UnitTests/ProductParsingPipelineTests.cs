using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class ProductParsingPipelineTests
{
    private static OcrBlock B(string text,double x,double y)=>new(){Text=text,Confidence=1,BoundingBox=[new(x,y),new(x+100,y),new(x+100,y+10),new(x,y+10)]};
    private static OcrRow R(params OcrBlock[] blocks)=>new(){Blocks=blocks};
    private static OcrRow[] Rows(string price,string raw,string payment,string qty="1 ШТ ×")=>
    [R(B("КАССОВЫЙ ЧЕК",0,0)),R(B("НАИМЕНОВАНИЕ КОЛ-ВО ЦЕНА СТОИМОСТЬ",0,30)),
     R(B("МОЛОКО",0,60),B(qty,150,60)),R(B(price,150,75),B(raw,250,75)),
     R(B("ИТОГ:",0,100)),R(B("89.99",0,130)),R(B("ОПЛАТА: БЕЗНАЛИЧНЫМИ",0,160)),R(B(payment,0,190))];
    [Theory]
    [InlineData("39.99","£9.99","89.99","1 ШТ ×",true)]
    [InlineData("89.99","£9.99","89.99","1 ШТ ×",true)]
    [InlineData("39.99","£9.99","79.99","1 ШТ ×",false)]
    [InlineData("39.98","£9.99","89.99","1 ШТ ×",false)]
    [InlineData("39.99","£9.98","89.99","1 ШТ ×",false)]
    [InlineData("39.99","89.99","89.99","1 ШТ ×",false)]
    [InlineData("39.99","£9.99","89.99","2 ШТ ×",false)]
    public void InferredPriceNeedsIndependentPayment(string price,string raw,string payment,string qty,bool expected)
    {
        var rows=Rows(price,raw,payment,qty);
        var item=ProductParsingPipeline.RecoverSingleMultilineName(rows);
        if(!expected){Assert.Null(item);return;}
        Assert.NotNull(item);Assert.Equal("МОЛОКО",item.Name);Assert.Equal(1d,item.Quantity);Assert.Equal(89.99d,item.Price);Assert.Equal(89.99d,item.Total);
        Assert.True(item.AdditionalFields!["price_inferred"].GetBoolean());
        Assert.Equal(new[]{price,raw},item.AdditionalFields["ocr_price_tokens"].EnumerateArray().Select(v=>v.GetString()).ToArray());
        Assert.Equal(raw,rows[3].Blocks[1].Text);
    }
    [Fact]
    public void EmptyInputProducesNoProductCandidates()
    {
        Assert.Empty(ProductParsingPipeline.ParseProductCandidates([]));
        Assert.Empty(ProductParsingPipeline.Prepare([], _=>throw new InvalidOperationException()));
    }
}
