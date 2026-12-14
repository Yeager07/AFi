using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;
public sealed class PharmacyParserTests
{
    public sealed record ExpectedItem(string Name,string Raw,double Quantity,double Price,double Total);
    private static OcrRow Row(string text)=>new(){Blocks=[new OcrBlock{Text=text,Confidence=1,BoundingBox=[new(0,0),new(100,0),new(100,10),new(0,10)]}]};
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"ЦЕНА 2 * 50.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","2 * 50.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","2 * 50.00 =100.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 0,5 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",0.5d,50.0d,25.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 1.25 * 19.99"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",1.25d,19.99d,24.987499999999997d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 3 * 0.10"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",3.0d,0.1d,0.30000000000000004d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 0 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",0.0d,50.0d,0.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 1 * 0.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",1.0d,0.0d,0.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50,00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 × 50.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.0"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","НДС 10%","ЦЕНА 2 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА повреждена","ЦЕНА 2 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","2) ВИТАМИН","ЦЕНА 1 * 20.00"},new ExpectedItem[]{new ExpectedItem("ВИТАМИН","ВИТАМИН",1.0d,20.0d,20.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00","ЦЕНА 1 * 20.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00","2) ВИТАМИН","ЦЕНА 1 * 20.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d),new ExpectedItem("ВИТАМИН","ВИТАМИН",1.0d,20.0d,20.0d)}};
        yield return new object[]{new string[]{"  12)  ВИТАМИН . ","ЦЕНА 1 * 20.00"},new ExpectedItem[]{new ExpectedItem("ВИТАМИН","ВИТАМИН",1.0d,20.0d,20.0d)}};
        yield return new object[]{new string[]{"1. ПАРАЦЕТАМОЛ","ЦЕНА 1 * 20.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ...","ЦЕНА 1 * 20.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","цена 2*50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 5О.00"},new ExpectedItem[]{}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.009"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00 3 * 20.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА ٢ * ٥٠.٠٠"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
        yield return new object[]{new string[]{"1) ПАРАЦЕТАМОЛ","ЦЕНА 2 * 50.00 =999.00"},new ExpectedItem[]{new ExpectedItem("ПАРАЦЕТАМОЛ","ПАРАЦЕТАМОЛ",2.0d,50.0d,100.0d)}};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(string[] lines,ExpectedItem[] expected)
    {
        var actual=PharmacyParser.ParsePharmacy(lines.Select(Row).ToArray());
        Assert.Equal(expected,actual.Select(i=>new ExpectedItem(i.Name,i.NameRaw,i.Quantity,i.Price,i.Total)).ToArray());
        Assert.All(actual,i=>Assert.Null(i.AdditionalFields));
    }
    [Fact]
    public void RejectsNonFiniteAmounts()
    {
        Assert.Empty(PharmacyParser.ParsePharmacy([Row("1) ВИТАМИН"),Row("ЦЕНА "+new string('9',400)+" * 50.00")]));
    }
}
