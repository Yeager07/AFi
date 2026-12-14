using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class PurchaseQuantityParserTests
{
    public static IEnumerable<object[]> Cases()
    {
        yield return new object[]{"",false,1.0d,-1,0,"","",""};
        yield return new object[]{"МОЛОКО",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 ШТ ×",true,1.0d,0,6,"1","ШТ"," ×"};
        yield return new object[]{"2 ШТ X",true,2.0d,0,6,"2","ШТ"," X"};
        yield return new object[]{"0.954 КГ × 339.99 324.35",true,0.954d,0,10,"0.954","КГ"," ×"};
        yield return new object[]{"1.258 КГ 139.99 176.11",true,1.258d,0,8,"1.258","КГ",""};
        yield return new object[]{"1.258 КГ",false,1.0d,-1,0,"","",""};
        yield return new object[]{"2.О20 КГ × 49.99 100.98",true,2.02d,0,10,"2.О20","КГ"," ×"};
        yield return new object[]{"1,5 ШТ ×",false,1.0d,-1,0,"","",""};
        yield return new object[]{"0 ШТ ×",false,1.0d,-1,0,"","",""};
        yield return new object[]{"500 Г МОЛОКО 1 ШТ × 10.00 10.00",true,1.0d,13,6,"1","ШТ"," ×"};
        yield return new object[]{"500 Г",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 КГ",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 КГ ×",true,1.0d,0,6,"1","КГ"," ×"};
        yield return new object[]{"0.5 KG 100.00 50.00",true,0.5d,0,6,"0.5","KG",""};
        yield return new object[]{"0.5 KG 100.00 51.00",false,1.0d,-1,0,"","",""};
        yield return new object[]{"0.5 КХ × 100.00 50.00",true,0.5d,0,8,"0.5","КХ"," ×"};
        yield return new object[]{"0.5 КХ × 100.00 51.00",false,1.0d,-1,0,"","",""};
        yield return new object[]{"0.В КГ × 100.00 80.00",true,0.8d,0,8,"0.В","КГ"," ×"};
        yield return new object[]{"0.В КГ × 100.00 70.00",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 T",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 T ×",true,1.0d,0,5,"1","T"," ×"};
        yield return new object[]{"2 WT",true,2.0d,0,4,"2","WT",""};
        yield return new object[]{"2 VT ×",true,2.0d,0,6,"2","VT"," ×"};
        yield return new object[]{"2 УТ ×",false,1.0d,-1,0,"","",""};
        yield return new object[]{"2 ИТ ×",true,2.0d,0,6,"2","ИТ"," ×"};
        yield return new object[]{"3 ШГ ×",true,3.0d,0,6,"3","ШГ"," ×"};
        yield return new object[]{"1 ОШТ ×",true,1.0d,0,7,"1","ОШТ"," ×"};
        yield return new object[]{"1.0 ШТ",true,1.0d,0,6,"1.0","ШТ",""};
        yield return new object[]{"1.000 ШТ",true,1.0d,0,8,"1.000","ШТ",""};
        yield return new object[]{"1 ШТ 2 ШТ",true,2.0d,5,4,"2","ШТ",""};
        yield return new object[]{"1 ШТ × 2 ШТ",true,1.0d,0,6,"1","ШТ"," ×"};
        yield return new object[]{"1 ШТ 2 ШТ ×",true,2.0d,5,6,"2","ШТ"," ×"};
        yield return new object[]{"1 ШТ × 2 ШТ ×",true,2.0d,7,6,"2","ШТ"," ×"};
        yield return new object[]{"1 ШТ ×ABC",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"A1 ШТ",false,1.0d,-1,0,"","",""};
        yield return new object[]{"А1 ШТ",false,1.0d,-1,0,"","",""};
        yield return new object[]{"-1 ШТ",true,1.0d,1,4,"1","ШТ",""};
        yield return new object[]{"1 ШТ.",true,1.0d,0,5,"1","ШТ",""};
        yield return new object[]{"1 ШТ,",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"1 ШТ;",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"1 ШТ:",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"1 ШТ ×",true,1.0d,0,6,"1","ШТ"," ×"};
        yield return new object[]{"1\u001cШТ ×",true,1.0d,0,6,"1","ШТ"," ×"};
        yield return new object[]{"0.5 ГР ×",true,0.5d,0,8,"0.5","ГР"," ×"};
        yield return new object[]{"0.5 G ×",true,0.5d,0,7,"0.5","G"," ×"};
        yield return new object[]{"0.5 KΓ ×",true,0.5d,0,8,"0.5","KΓ"," ×"};
        yield return new object[]{"0.5 KГ ×",true,0.5d,0,8,"0.5","KГ"," ×"};
        yield return new object[]{"0.5 КX × 100.00 50.00",true,0.5d,0,8,"0.5","КX"," ×"};
        yield return new object[]{"0.5 KХ × 100.00 50.00",true,0.5d,0,8,"0.5","KХ"," ×"};
        yield return new object[]{"0.5 KX × 100.00 50.00",true,0.5d,0,8,"0.5","KX"," ×"};
        yield return new object[]{"0.5 КГ 100.00 50.01",true,0.5d,0,6,"0.5","КГ",""};
        yield return new object[]{"0.5 КГ 100.00 50.03",false,1.0d,-1,0,"","",""};
        yield return new object[]{"0.5 КГ × 100.00 60.00",true,0.5d,0,8,"0.5","КГ"," ×"};
        yield return new object[]{"3.2% МОЛОКО 1 ШТ ×",true,1.0d,12,6,"1","ШТ"," ×"};
        yield return new object[]{"1 ШТ 50.00 50.00",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"1 ШТ × 50.00 50.00",true,1.0d,0,6,"1","ШТ"," ×"};
        yield return new object[]{"О ШТ ×",false,1.0d,-1,0,"","",""};
        yield return new object[]{"O1 ШТ ×",true,1.0d,0,7,"O1","ШТ"," ×"};
        yield return new object[]{"1.О ШТ ×",true,1.0d,0,8,"1.О","ШТ"," ×"};
        yield return new object[]{"1,В ШТ × 10.00 18.00",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1.0 КГ 100.00 100.00",true,1.0d,0,6,"1.0","КГ",""};
        yield return new object[]{"0,001 КГ ×",true,0.001d,0,10,"0,001","КГ"," ×"};
        yield return new object[]{"1ШТ*",true,1.0d,0,4,"1","ШТ","*"};
        yield return new object[]{"2шт x",true,2.0d,0,5,"2","шт"," x"};
        yield return new object[]{"2шт х",true,2.0d,0,5,"2","шт"," х"};
        yield return new object[]{"2шт *",true,2.0d,0,5,"2","шт"," *"};
        yield return new object[]{"2шт ×",true,2.0d,0,5,"2","шт"," ×"};
        yield return new object[]{"1.25 КГ × 10.00 12.50",true,1.25d,0,9,"1.25","КГ"," ×"};
        yield return new object[]{"1 ШТ. 2 ШТ.",true,2.0d,6,5,"2","ШТ",""};
        yield return new object[]{"2 ВТ ×",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 УТ",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1 UT ×",true,1.0d,0,6,"1","UT"," ×"};
        yield return new object[]{"1 VГ ×",true,1.0d,0,6,"1","VГ"," ×"};
        yield return new object[]{"1 VF ×",true,1.0d,0,6,"1","VF"," ×"};
        yield return new object[]{"1 ШТ\n",true,1.0d,0,4,"1","ШТ",""};
        yield return new object[]{"1 КГ\n",false,1.0d,-1,0,"","",""};
        yield return new object[]{"1.5 КГ 2.00 3.00",true,1.5d,0,6,"1.5","КГ",""};
        yield return new object[]{"1.5 КГ 2.00 4.00",false,1.0d,-1,0,"","",""};
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesPython(string text,bool found,double quantity,int index,int length,string num,string unit,string mult)
    {
        var r=PurchaseQuantityParser.Parse(text);
        Assert.Equal(found,r.Match is not null);Assert.Equal(quantity,r.Quantity);
        Assert.Equal(index,r.Match?.Index??-1);Assert.Equal(length,r.Match?.Length??0);
        Assert.Equal(num,r.Match?.Groups["num"].Value??"");Assert.Equal(unit,r.Match?.Groups["unit"].Value??"");Assert.Equal(mult,r.Match?.Groups["mult"].Value??"");
        Assert.Equal((found,quantity),PurchaseQuantityParser.PurchaseQuantity(text));
    }
}
