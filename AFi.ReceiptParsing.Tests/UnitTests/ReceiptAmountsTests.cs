using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ReceiptAmountsTests
{
    private static OcrRow[] Rows(string[] lines) => lines.Select(s=>new OcrRow { Blocks=new[]{new OcrBlock { Text=s, Confidence=1, BoundingBox=[new(0,0),new(10,0),new(10,10),new(0,10)] }} }).ToArray();
    public static IEnumerable<object[]> PriceCases()
    {
        yield return new object[]{"",false,new double[]{}};
        yield return new object[]{"",true,new double[]{}};
        yield return new object[]{"12.34",false,new double[]{12.34}};
        yield return new object[]{"12.34",true,new double[]{12.34}};
        yield return new object[]{"12.3",false,new double[]{12.3}};
        yield return new object[]{"12.3",true,new double[]{12.3}};
        yield return new object[]{"1.234",false,new double[]{}};
        yield return new object[]{"1.234",true,new double[]{234.0}};
        yield return new object[]{"1.23.45",false,new double[]{23.45}};
        yield return new object[]{"1.23.45",true,new double[]{23.45}};
        yield return new object[]{"1,25",false,new double[]{}};
        yield return new object[]{"1,25",true,new double[]{}};
        yield return new object[]{"0.00",false,new double[]{0.0}};
        yield return new object[]{"0.00",true,new double[]{0.0}};
        yield return new object[]{"-12.34",false,new double[]{12.34}};
        yield return new object[]{"-12.34",true,new double[]{12.34}};
        yield return new object[]{"1O0.99",false,new double[]{100.99}};
        yield return new object[]{"1O0.99",true,new double[]{100.99}};
        yield return new object[]{"НДС 22% 12.34",false,new double[]{12.34}};
        yield return new object[]{"НДС 22% 12.34",true,new double[]{12.34}};
        yield return new object[]{"00099",false,new double[]{}};
        yield return new object[]{"00099",true,new double[]{}};
        yield return new object[]{"100",false,new double[]{}};
        yield return new object[]{"100",true,new double[]{100.0}};
        yield return new object[]{"99",false,new double[]{}};
        yield return new object[]{"99",true,new double[]{}};
        yield return new object[]{"123456",false,new double[]{}};
        yield return new object[]{"123456",true,new double[]{}};
        yield return new object[]{"00100 400",false,new double[]{}};
        yield return new object[]{"00100 400",true,new double[]{100.0}};
        yield return new object[]{"99999",false,new double[]{}};
        yield return new object[]{"99999",true,new double[]{99999.0}};
        yield return new object[]{"12.34 567",false,new double[]{12.34}};
        yield return new object[]{"12.34 567",true,new double[]{12.34}};
        yield return new object[]{"123 45.67",false,new double[]{45.67}};
        yield return new object[]{"123 45.67",true,new double[]{45.67}};
        yield return new object[]{"123.456 789",false,new double[]{}};
        yield return new object[]{"123.456 789",true,new double[]{123.0}};
        yield return new object[]{"٠١٢.٣٤",false,new double[]{12.34}};
        yield return new object[]{"٠١٢.٣٤",true,new double[]{12.34}};
        yield return new object[]{"1.2,3",false,new double[]{}};
        yield return new object[]{"1.2,3",true,new double[]{}};
        yield return new object[]{"3.14.159",false,new double[]{}};
        yield return new object[]{"3.14.159",true,new double[]{159.0}};
        yield return new object[]{"000.01",false,new double[]{0.01}};
        yield return new object[]{"000.01",true,new double[]{0.01}};
        yield return new object[]{"12.34\n5.6",false,new double[]{12.34,5.6}};
        yield return new object[]{"12.34\n5.6",true,new double[]{12.34,5.6}};
    }
    [Theory] [MemberData(nameof(PriceCases))]
    public void ExtractMatchesPython(string text,bool allowInteger,double[] expected) => Assert.Equal(expected,ReceiptAmounts.ExtractPrices(text,allowInteger).ToArray());
    [Theory]
    [InlineData("",false)]
    [InlineData(" :*= ",false)]
    [InlineData("123",true)]
    [InlineData("12.34",true)]
    [InlineData("123,45",true)]
    [InlineData("-12",false)]
    [InlineData("12\t34",false)]
    [InlineData("12 34",true)]
    [InlineData("²³",true)]
    [InlineData("Ⅲ",false)]
    [InlineData("١٢٣",true)]
    [InlineData("111111111111111",true)]
    [InlineData("1111111111111111",false)]
    [InlineData("*123.45;",true)]
    [InlineData("1\n2",false)]
    [InlineData("1 ₽",false)]
    [InlineData("１１２",true)]
    [InlineData("1.2.3",true)]
    [InlineData("\u001c12",false)]
    [InlineData("1  2",true)]
    public void CleanNumberMatchesPython(string text,bool expected) => Assert.Equal(expected,ReceiptAmounts.IsCleanNumberRow(text));
    public static IEnumerable<object[]> TotalCases()
    {
        yield return new object[]{new string[]{},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ 12.34"},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГО: 12,3 ₽"},new decimal[]{12.3m},false};
        yield return new object[]{new string[]{"ИТОГ 0"},new decimal[]{0m},false};
        yield return new object[]{new string[]{"ИТОГ:","123"},new decimal[]{123m},false};
        yield return new object[]{new string[]{"ИТОГ.","12,34"},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГ:","− 12.34"},new decimal[]{-12.34m},false};
        yield return new object[]{new string[]{"ИТОГ:","-12.34"},new decimal[]{-12.34m},false};
        yield return new object[]{new string[]{"ИТОГ –12.34"},new decimal[]{-12.34m},false};
        yield return new object[]{new string[]{"ИТОГ -12.34"},new decimal[]{-12.34m},false};
        yield return new object[]{new string[]{"ИТОГ 1.234"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ 1.00 2.00"},new decimal[]{},true};
        yield return new object[]{new string[]{"ИТОГ 1.00 1.0"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ 1.00 1,00"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ 12.34","ИТОГ 12.35"},new decimal[]{12.34m,12.35m},false};
        yield return new object[]{new string[]{"ИТОГ 12.34","ИТОГ 12.34"},new decimal[]{12.34m,12.34m},false};
        yield return new object[]{new string[]{"ИТОГ КОМИССИЯ 1.00"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ БОНУСЫ 1.00"},new decimal[]{},false};
        yield return new object[]{new string[]{"К ОПЛАТЕ: 12.34 РУБ."},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГО К ОПЛАТЕ -12.34"},new decimal[]{-12.34m},false};
        yield return new object[]{new string[]{"МТОГ 12"},new decimal[]{12m},false};
        yield return new object[]{new string[]{"НТОГ 12"},new decimal[]{12m},false};
        yield return new object[]{new string[]{"ИТОГ 12 Р"},new decimal[]{12m},false};
        yield return new object[]{new string[]{"ИТОГ 12.34 РУБ"},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГ 12.34 RUB"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ\u001c12.34"},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГ ١٢.٣٤"},new decimal[]{12.34m},false};
        yield return new object[]{new string[]{"ИТОГ 1.00 2.0 1.00"},new decimal[]{},true};
        yield return new object[]{new string[]{"ИТОГ 1 2"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ:","НДС 12.34"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ=","12.34"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГОВАЯ СТРОКА 12.34"},new decimal[]{},false};
        yield return new object[]{new string[]{"ИТОГ 1.00\u001c2.00"},new decimal[]{},true};
        yield return new object[]{new string[]{"ИТОГО ОПЛАТЕ 10.00"},new decimal[]{10.00m},false};
        yield return new object[]{new string[]{"ИТОГ 1.00 1.00 1.00"},new decimal[]{},false};
    }
    [Theory] [MemberData(nameof(TotalCases))]
    public void ExplicitMatchesPython(string[] lines,decimal[] expected,bool ambiguous)
    {
        var rows=Rows(lines);
        Assert.Equal(expected,ReceiptAmounts.ExplicitTotals(rows,(_,_)=>false,_=>false).ToArray());
        Assert.Equal(ambiguous,ReceiptAmounts.HasAmbiguousTotalRow(rows));
    }
    [Fact]
    public void HyphenNeedsIndependentConfirmation()
    {
        var rows=Rows(["ИТОГ -12.34"]);
        Assert.Equal(new[]{-12.34m},ReceiptAmounts.ExplicitTotals(rows,(_,_)=>false,_=>true).ToArray());
        Assert.Equal(new[]{12.34m},ReceiptAmounts.ExplicitTotals(rows,(_,amount)=>amount==12.34m,_=>throw new Exception("Unexpected tax call")).ToArray());
        Assert.Equal(new[]{12.34m},ReceiptAmounts.ExplicitTotals(Rows(["ИТОГО К ОПЛАТЕ -12.34"]),(_,_)=>false,_=>true).ToArray());
        Assert.Equal(new[]{-12.34m},ReceiptAmounts.ExplicitTotals(Rows(["ИТОГ −12.34"]),(_,_)=>throw new Exception("Unexpected confirmation"),_=>true).ToArray());
    }
    [Fact]
    public void OversizedDecimalIsNotSilentlyRounded() => Assert.Throws<OverflowException>(()=>ReceiptAmounts.ExplicitTotals(Rows(["ИТОГ 99999999999999999999999999999999999999"]),(_,_)=>false,_=>false));
}
