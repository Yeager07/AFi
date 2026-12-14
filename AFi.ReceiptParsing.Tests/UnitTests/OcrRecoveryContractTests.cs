using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrRecoveryContractTests
{
    private static OcrBlock B(string text, double x, double y, double w=100, double h=40, double confidence=.9) => new()
    { Text=text, Confidence=confidence, BoundingBox=[new(x,y-h/2),new(x+w,y-h/2),new(x+w,y+h/2),new(x,y+h/2)] };
    private static OcrRow R(params OcrBlock[] blocks) => new() { Blocks=blocks };
    private static ReceiptItem? Parse(string text) => ProductRowParser.ParseProductRow(text);
    private static double? Total(IReadOnlyList<OcrRow> rows) => ReceiptTotalResolver.FindTotal(rows,
        ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
    private static IReadOnlyList<OcrRow> Prepare(IEnumerable<OcrBlock> blocks) => ReceiptParsingPipeline.Prepare(blocks);
    private static ReceiptItem Fake() => new() { Name="Товар", NameRaw="Товар", Quantity=1, Price=999, Total=999 };
    private static double Y(OcrBlock b) => b.BoundingBox.Average(p=>p.Y);
    // Исходная товарная зона из test_merged_rows.py, без приватных файлов.
    private static OcrBlock[] Monetka() =>
    [
        new() { Text="НАИМЕНОВАНИЕ", Confidence=0.8517321944236755, BoundingBox=[new(351,760),new(432,765),new(431,783),new(350,778)] },
        new() { Text="HAC", Confidence=0.7725052833557129, BoundingBox=[new(522,768),new(548,768),new(548,788),new(522,788)] },
        new() { Text="КОЛ-ВО", Confidence=0.6535741686820984, BoundingBox=[new(572,767),new(617,765),new(618,784),new(573,787)] },
        new() { Text="ЦЕHA", Confidence=0.695645809173584, BoundingBox=[new(643,766),new(675,766),new(675,785),new(643,785)] },
        new() { Text="СТОИМОСТЬ", Confidence=0.9571417570114136, BoundingBox=[new(693,768),new(755,767),new(756,785),new(693,786)] },
        new() { Text="РИС КРУГЛОЗЕРНИ УВЕЛКА К/ НДС103", Confidence=0.8629665374755859, BoundingBox=[new(350,776),new(567,785),new(566,805),new(349,796)] },
        new() { Text="КРУПА ГРЕЧНЕВАЯ ЯДРИЦА УВЕ НДС10Ъ", Confidence=0.9215325713157654, BoundingBox=[new(350,791),new(567,801),new(566,822),new(349,812)] },
        new() { Text="1.000ШТ.X", Confidence=0.8260700106620789, BoundingBox=[new(573,784),new(643,780),new(644,798),new(574,802)] },
        new() { Text="1.000ШТ. X", Confidence=0.7637995481491089, BoundingBox=[new(573,801),new(642,796),new(644,814),new(575,819)] },
        new() { Text="89.99", Confidence=0.9972009658813477, BoundingBox=[new(655,783),new(693,783),new(693,801),new(655,801)] },
        new() { Text="69.99", Confidence=0.9964079856872559, BoundingBox=[new(656,799),new(693,799),new(693,817),new(656,817)] },
        new() { Text="89.99", Confidence=0.9978199005126953, BoundingBox=[new(719,784),new(756,784),new(756,802),new(719,802)] },
        new() { Text="69.99", Confidence=0.998714804649353, BoundingBox=[new(719,800),new(756,800),new(756,818),new(719,818)] },
        new() { Text="МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА В НДС10", Confidence=0.9387211799621582, BoundingBox=[new(350,808),new(567,817),new(566,837),new(349,828)] },
        new() { Text="БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10", Confidence=0.932505190372467, BoundingBox=[new(350,824),new(567,833),new(566,853),new(349,844)] },
        new() { Text="1.000ШТ.X", Confidence=0.8026232123374939, BoundingBox=[new(573,817),new(643,813),new(644,831),new(574,835)] },
        new() { Text="1.000UT.X", Confidence=0.817733883857727, BoundingBox=[new(573,833),new(642,829),new(643,847),new(574,851)] },
        new() { Text="74.99", Confidence=0.9953913688659668, BoundingBox=[new(655,828),new(693,831),new(692,850),new(654,847)] },
        new() { Text="69.99", Confidence=0.9250219464302063, BoundingBox=[new(656,813),new(693,816),new(692,835),new(655,832)] },
        new() { Text="74.99", Confidence=0.9979874491691589, BoundingBox=[new(719,831),new(756,831),new(756,849),new(719,849)] },
        new() { Text="69.99", Confidence=0.9964507818222046, BoundingBox=[new(720,817),new(755,817),new(755,832),new(720,832)] },
        new() { Text="ЯИЦО КУРИНОЕ С1/СО УПАК. 1 НДС10", Confidence=0.9324919581413269, BoundingBox=[new(350,840),new(567,849),new(566,869),new(349,860)] },
        new() { Text="1.000ШТ. X", Confidence=0.7998746037483215, BoundingBox=[new(572,850),new(641,845),new(643,863),new(574,868)] },
        new() { Text="119.99", Confidence=0.9983005523681641, BoundingBox=[new(650,846),new(692,846),new(692,864),new(650,864)] },
        new() { Text="119.99", Confidence=0.9952401518821716, BoundingBox=[new(714,849),new(755,849),new(755,864),new(714,864)] },
        new() { Text="КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫИ НДС10", Confidence=0.8827706575393677, BoundingBox=[new(350,855),new(567,866),new(566,887),new(349,876)] },
        new() { Text="ЯБЛОКО ГОЛДЕН, КГ", Confidence=0.9611081480979919, BoundingBox=[new(351,872),new(464,879),new(463,897),new(350,890)] },
        new() { Text="HAC10%", Confidence=0.9185670018196106, BoundingBox=[new(522,882),new(566,882),new(566,900),new(522,900)] },
        new() { Text="1.000UT.X", Confidence=0.7894262671470642, BoundingBox=[new(572,866),new(643,862),new(644,880),new(573,884)] },
        new() { Text="0.958KG X", Confidence=0.8608850836753845, BoundingBox=[new(572,881),new(637,878),new(637,896),new(572,899)] },
        new() { Text="159.99", Confidence=0.9973127841949463, BoundingBox=[new(649,862),new(693,862),new(693,881),new(649,881)] },
        new() { Text="149.99", Confidence=0.9975504279136658, BoundingBox=[new(650,880),new(692,880),new(692,895),new(650,895)] },
        new() { Text="159.99", Confidence=0.9986721873283386, BoundingBox=[new(714,863),new(756,863),new(756,882),new(714,882)] },
        new() { Text="143.69", Confidence=0.9982350468635559, BoundingBox=[new(715,881),new(755,881),new(755,896),new(715,896)] },
        new() { Text="ФАРИ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10Е", Confidence=0.8952659964561462, BoundingBox=[new(350,888),new(567,898),new(566,918),new(349,908)] },
        new() { Text="1.000ШТ.X", Confidence=0.7981472015380859, BoundingBox=[new(573,897),new(642,894),new(642,912),new(573,915)] },
        new() { Text="199.99", Confidence=0.9982786178588867, BoundingBox=[new(650,896),new(691,896),new(691,911),new(650,911)] },
        new() { Text="199.99", Confidence=0.9965600967407227, BoundingBox=[new(714,897),new(755,897),new(755,912),new(714,912)] },
        new() { Text="СМЕСЬ МАГГИ НА ВТОРОЕ НЕЖН НДС22%", Confidence=0.9399166107177734, BoundingBox=[new(350,906),new(567,915),new(566,935),new(349,926)] },
        new() { Text="ИТОГ:.", Confidence=0.8555272221565247, BoundingBox=[new(351,922),new(395,926),new(393,944),new(349,940)] },
        new() { Text="1.000ШТ.X", Confidence=0.8541117906570435, BoundingBox=[new(572,915),new(642,912),new(642,930),new(572,933)] },
        new() { Text="84.99", Confidence=0.9985209703445435, BoundingBox=[new(654,912),new(692,912),new(692,930),new(654,930)] },
        new() { Text="1013.61", Confidence=0.9983232617378235, BoundingBox=[new(705,929),new(755,929),new(755,947),new(705,947)] },
        new() { Text="84.99", Confidence=0.9984865188598633, BoundingBox=[new(718,913),new(756,913),new(756,931),new(718,931)] },
    ];

    private static OcrBlock[] Phone13() =>
    [
        new() { Text="КАССОВЫЙ ЧЕК ПРИХОД", Confidence=0.8562267422676086, BoundingBox=[new(621,809),new(1029,820),new(1028,888),new(619,877)] },
        new() { Text="4EK: 0.000.000", Confidence=0.9211364388465881, BoundingBox=[new(166,854),new(563,862),new(562,920),new(165,912)] },
        new() { Text="НАИМЕНОВАНИЕ", Confidence=0.9335282444953918, BoundingBox=[new(148,956),new(495,967),new(493,1022),new(146,1011)] },
        new() { Text="HDC", Confidence=0.745934009552002, BoundingBox=[new(932,978),new(1032,978),new(1032,1051),new(932,1051)] },
        new() { Text="КОЛ-ВО", Confidence=0.7751476764678955, BoundingBox=[new(1156,977),new(1343,974),new(1344,1039),new(1157,1042)] },
        new() { Text="I", Confidence=0.22365255653858185, BoundingBox=[new(1482,975),new(1523,977),new(1520,1040),new(1479,1038)] },
        new() { Text="EHA", Confidence=0.9667819142341614, BoundingBox=[new(142,1004),new(239,1010),new(236,1073),new(138,1067)] },
        new() { Text="СТОИМОСТЬ", Confidence=0.9806540012359619, BoundingBox=[new(348,1014),new(613,1024),new(611,1084),new(346,1074)] },
        new() { Text="ЭНЕРГЕТИЧЕСКИЙ НАПИТОК ТОРН НДС22%", Confidence=0.8595982789993286, BoundingBox=[new(135,1059),new(1115,1086),new(1113,1157),new(133,1130)] },
        new() { Text="1.00ОШТ. X", Confidence=0.8710377812385559, BoundingBox=[new(1164,1088),new(1461,1088),new(1461,1151),new(1164,1151)] },
        new() { Text="89.99", Confidence=0.8991756439208984, BoundingBox=[new(162,1117),new(322,1123),new(319,1186),new(159,1179)] },
        new() { Text="£9.99", Confidence=0.9085251688957214, BoundingBox=[new(459,1127),new(614,1135),new(611,1197),new(456,1189)] },
        new() { Text="[1+]0000", Confidence=0.9326026439666748, BoundingBox=[new(132,1171),new(410,1177),new(408,1251),new(131,1246)] },
        new() { Text="ИТ0Г:..", Confidence=0.5729334950447083, BoundingBox=[new(123,1285),new(300,1289),new(299,1343),new(122,1338)] },
        new() { Text="..89.99", Confidence=0.9710251092910767, BoundingBox=[new(1336,1308),new(1493,1311),new(1492,1362),new(1334,1358)] },
        new() { Text="ЕК ПЮЧАЯ НАЛОГИ: СУММА НДС", Confidence=0.8872206211090088, BoundingBox=[new(116,1334),new(705,1344),new(704,1409),new(115,1398)] },
        new() { Text="22", Confidence=0.9977684617042542, BoundingBox=[new(681,1353),new(771,1353),new(771,1403),new(681,1403)] },
        new() { Text=".16.23", Confidence=0.9901172518730164, BoundingBox=[new(1347,1360),new(1496,1364),new(1495,1418),new(1345,1414)] },
        new() { Text="СГЛАТА: БЕЗНАЛИ- НЫМИ..", Confidence=0.8780858516693115, BoundingBox=[new(119,1394),new(604,1403),new(603,1458),new(118,1449)] },
        new() { Text="..89.99", Confidence=0.9814754128456116, BoundingBox=[new(1338,1415),new(1496,1420),new(1495,1471),new(1336,1466)] },
    ];

    private static OcrBlock[] Audit10() =>
    [
        new() { Text="КАССОВЫЙ ЧЕК ПРИХОД", Confidence=0.7303120493888855, BoundingBox=[new(513,935),new(868,938),new(868,985),new(512,982)] },
        new() { Text="K: 0.000.000", Confidence=0.9229294657707214, BoundingBox=[new(130,986),new(463,980),new(464,1039),new(131,1045)] },
        new() { Text="АИМЕНОВАНИЕ", Confidence=0.955244243144989, BoundingBox=[new(136,1082),new(416,1082),new(416,1134),new(136,1134)] },
        new() { Text="HDC", Confidence=0.7434196472167969, BoundingBox=[new(790,1077),new(880,1077),new(880,1142),new(790,1142)] },
        new() { Text="КОЛ-BO", Confidence=0.6222129464149475, BoundingBox=[new(981,1077),new(1145,1073),new(1146,1133),new(982,1137)] },
        new() { Text="U", Confidence=0.1335718184709549, BoundingBox=[new(1255,1083),new(1287,1083),new(1287,1133),new(1255,1133)] },
        new() { Text="EHA", Confidence=0.9273087978363037, BoundingBox=[new(134,1129),new(215,1129),new(215,1181),new(134,1181)] },
        new() { Text="СТОИМОСТЬ", Confidence=0.929622232913971, BoundingBox=[new(298,1129),new(513,1129),new(513,1181),new(298,1181)] },
        new() { Text="АРТОФЕЛЬ КГ", Confidence=0.8974624872207642, BoundingBox=[new(134,1172),new(423,1172),new(423,1231),new(134,1231)] },
        new() { Text="HDC10X 2.020KГ X", Confidence=0.8529577255249023, BoundingBox=[new(791,1172),new(1218,1169),new(1219,1231),new(792,1234)] },
        new() { Text="49.99", Confidence=0.9389218091964722, BoundingBox=[new(155,1218),new(281,1220),new(280,1276),new(154,1274)] },
        new() { Text="100.98", Confidence=0.9991684556007385, BoundingBox=[new(371,1221),new(518,1221),new(518,1276),new(371,1276)] },
        new() { Text="ИTOF:..", Confidence=0.5091651678085327, BoundingBox=[new(135,1263),new(266,1263),new(266,1313),new(135,1313)] },
        new() { Text="100.98", Confidence=0.9609896540641785, BoundingBox=[new(1158,1263),new(1272,1263),new(1272,1314),new(1158,1314)] },
        new() { Text="ЕКПЮЧАЯ НАЛОГИ: СУММА НДС 10Е...", Confidence=0.8562111854553223, BoundingBox=[new(131,1309),new(697,1312),new(697,1359),new(131,1356)] },
        new() { Text="..9.18", Confidence=0.9201993942260742, BoundingBox=[new(1157,1311),new(1271,1311),new(1271,1359),new(1157,1359)] },
        new() { Text="ПАТЯ: БЕЗНАЛИЧНЫМИ....", Confidence=0.8252939581871033, BoundingBox=[new(128,1355),new(550,1358),new(550,1406),new(128,1403)] },
        new() { Text="..100.98", Confidence=0.9339251518249512, BoundingBox=[new(1121,1356),new(1269,1356),new(1269,1403),new(1121,1403)] },
    ];

    private static IEnumerable<OcrBlock> Recovered(IReadOnlyList<OcrRow> rows) =>
        rows.SelectMany(r=>r.Blocks).Where(b=>b.MarkerRecovered);
    private static IReadOnlyList<ReceiptItem> Items(IReadOnlyList<OcrRow> rows) =>
        ReceiptParsingPipeline.ParseStructuredItems(rows);
    private static OcrBlock WithY(OcrBlock b, double y)
    {
        double dy=y-Y(b);
        return new OcrBlock { Text=b.Text, Confidence=b.Confidence,
            BoundingBox=b.BoundingBox.Select(p=>new OcrPoint(p.X,p.Y+dy)).ToArray() };
    }
    private static OcrBlock[] FirstTwoProducts(IReadOnlyList<OcrRow> rows) =>
        rows[1].Blocks.Concat(rows[2].Blocks).Select(b=>b.CopyForProcessing()).ToArray();

    [Fact]
    public void MonetkaReceipt()
    {
        var rows=Prepare(Monetka()); var items=Items(rows);
        Assert.Equal(9,items.Count);
        Assert.Equal(new[] {89.99,69.99,69.99,74.99,119.99,159.99,143.69,199.99,84.99},items.Select(i=>i.Total).ToArray());
        Assert.Equal(.958,items[6].Quantity); Assert.Equal(149.99,items[6].Price);
        Assert.Equal(1013.61,Total(rows));
        Assert.Equal(1013.61,items.Sum(i=>i.Quantity*i.Price),2);
    }

    [Fact]
    public void MonetkaTwoItems()
    {
        var rows=Prepare(Monetka());
        Assert.Equal(11,rows.Count);
        Assert.Contains("РИС",rows[1].Blocks[0].Text);
        Assert.Contains("КРУПА",rows[2].Blocks[0].Text);
    }

    [Fact]
    public void MonetkaTotalSeparated()
    {
        var rows=Prepare(Monetka());
        Assert.Contains("СМЕСЬ",rows[^2].Blocks[0].Text);
        Assert.Contains("ИТОГ",rows[^1].Blocks[0].Text);
    }

    [Fact]
    public void MonetkaAmbiguousGeometry()
    {
        var rows=Prepare(Monetka()); var blocks=FirstTwoProducts(rows);
        blocks[0]=WithY(blocks[0],(Y(blocks[1])+Y(blocks[rows[1].Blocks.Count+1]))/2);
        var row=R(blocks);
        Assert.Same(row,Assert.Single(MergedRowSplitter.SplitProductRow(row,Parse)));
    }

    [Fact]
    public void MonetkaInconsistentPrice()
    {
        var blocks=FirstTwoProducts(Prepare(Monetka()));
        blocks[3]=blocks[3].CopyForProcessing(text:"90.99");
        var row=R(blocks);
        Assert.Same(row,Assert.Single(MergedRowSplitter.SplitProductRow(row,Parse)));
    }

    [Fact]
    public void MissingCoordinatesRejectedBeforeSplit()
    {
        using var doc=JsonDocument.Parse("""[{"text":"1.000ШТ. X","confidence":1},{"text":"1.000ШТ. X","confidence":1}]""");
        Assert.Empty(OcrBlockDecoder.Decode(doc.RootElement));
        var block=new OcrBlock { Text="1.000ШТ. X", Confidence=1, BoundingBox=[] };
        Assert.Empty(Prepare([block,block]));
    }

    [Fact]
    public void PhoneMonetka13()
    {
        var rows=Prepare(Phone13()); var item=Assert.Single(Items(rows));
        Assert.Equal(ReceiptType.Products,ReceiptClassifier.Classify(rows));
        Assert.Equal("ЭНЕРГЕТИЧЕСКИЙ НАПИТОК ТОРН",item.Name);
        Assert.Equal(1d,item.Quantity); Assert.Equal(89.99,item.Price); Assert.Equal(89.99,item.Total); Assert.Equal(89.99,Total(rows));
        Assert.NotNull(item.AdditionalFields);
        Assert.True(item.AdditionalFields["price_inferred"].GetBoolean());
        Assert.Equal(new[] {"89.99","£9.99"},item.AdditionalFields["ocr_price_tokens"].EnumerateArray().Select(e=>e.GetString()).ToArray());
        var recovered=Assert.Single(Recovered(rows));
        Assert.Equal("ИТ0Г:..",recovered.TextRaw); Assert.Equal(.5729334950447083,recovered.Confidence);
    }

    [Fact]
    public void AuditMonetka10()
    {
        var rows=Prepare(Audit10()); var item=Assert.Single(Items(rows));
        Assert.Equal(ReceiptType.Products,ReceiptClassifier.Classify(rows));
        Assert.Equal("КАРТОФЕЛЬ КГ",item.Name);
        Assert.Equal(2.02,item.Quantity); Assert.Equal(49.99,item.Price); Assert.Equal(100.98,item.Total); Assert.Equal(100.98,Total(rows));
        Assert.False(item.AdditionalFields?.ContainsKey("price_inferred")??false);
    }

    [Fact]
    public void FiscalUnconfirmedPayment()
    {
        var blocks=Phone13(); blocks[^1]=blocks[^1].CopyForProcessing(text:"..79.99");
        var rows=Prepare(blocks);
        Assert.Empty(Recovered(rows)); Assert.Null(Total(rows));
        Assert.DoesNotContain(Items(rows),i=>i.Total==16.23);
    }

    [Fact]
    public void FiscalWithoutHeader()
    {
        var rows=Prepare(Phone13().Where(b=>b.Text!="КАССОВЫЙ ЧЕК ПРИХОД"));
        Assert.Empty(Recovered(rows));
    }

    [Fact]
    public void TaxIsNotProduct()
    {
        Assert.Null(Parse("ЕК ПЮЧАЯ НАЛОГИ: СУММА НДС 22 .16.23"));
    }

    [Fact]
    public void UnrelatedWeakText()
    {
        var blocks=Phone13(); var extra=blocks.Single(b=>b.Text=="ИТ0Г:..").CopyForProcessing(text:"ПОСТОРОННИЙ ТЕКСТ");
        var rows=Prepare(blocks.Append(extra));
        Assert.DoesNotContain(rows.SelectMany(r=>r.Blocks),b=>b.Text=="ПОСТОРОННИЙ ТЕКСТ");
    }

    [Fact]
    public void RawBlocksUnchanged()
    {
        var blocks=Phone13(); var before=blocks.Select(b=>(b.Text,b.Confidence,Points:b.BoundingBox.ToArray())).ToArray();
        var rows=Prepare(blocks); var second=Prepare(blocks);
        for(int i=0;i<blocks.Length;i++)
        {
            Assert.Equal(before[i].Text,blocks[i].Text); Assert.Equal(before[i].Confidence,blocks[i].Confidence);
            Assert.Equal(before[i].Points,blocks[i].BoundingBox); Assert.False(blocks[i].MarkerRecovered);
        }
        Assert.Equal(rows.Count,second.Count);
        for(int i=0;i<rows.Count;i++)
        {
            Assert.Equal(rows[i].Blocks.Count,second[i].Blocks.Count);
            for(int j=0;j<rows[i].Blocks.Count;j++)
            {
                var a=rows[i].Blocks[j]; var b=second[i].Blocks[j];
                Assert.Equal(a.Text,b.Text); Assert.Equal(a.Confidence,b.Confidence); Assert.Equal(a.BoundingBox,b.BoundingBox);
                Assert.Equal(a.MarkerRecovered,b.MarkerRecovered); Assert.Equal(a.TextRaw,b.TextRaw); Assert.Equal(a.ConfirmedTotal,b.ConfirmedTotal);
            }
        }
        Assert.Equal(89.99,Total(rows)); Assert.Single(Recovered(rows));
    }

    [Fact]
    public void UntrustedTotalMetadata()
    {
        var original=B("ИТОГ",0,100,confidence:.2);
        var fake=new OcrBlock { Text=original.Text, Confidence=original.Confidence, BoundingBox=original.BoundingBox, MarkerRecovered=true, ConfirmedTotal=999 };
        var rows=Prepare([B("НАИМЕНОВАНИЕ",0,20,300),fake]);
        Assert.Empty(Recovered(rows)); Assert.Null(Total(rows)); Assert.Empty(Items(rows));
    }

    [Fact]
    public void UntrustedDiscountMetadata()
    {
        var header=B("НАИМЕНОВАНИЕ",0,20,300).CopyForProcessing(discountConfirmation:new DiscountConfirmation(Fake(),"ИТОГ"));
        var rows=Prepare([header]);
        Assert.All(rows.SelectMany(r=>r.Blocks),b=>Assert.Null(b.DiscountConfirmation));
        Assert.Null(Total(rows)); Assert.Empty(Items(rows));
    }

    [Fact]
    public void UntrustedOrderMetadata()
    {
        var header=B("Бланк-Заказ",0,20,300).CopyForProcessing(orderFormItems:[Fake()]);
        var rows=Prepare([header,B("Оплачен",0,80),B("Товары",0,140)]);
        Assert.Equal(ReceiptType.Form,ReceiptClassifier.Classify(rows));
        Assert.All(rows.SelectMany(r=>r.Blocks),b=>Assert.Null(b.OrderFormItems));
        Assert.Empty(Items(rows));
    }

    [Fact]
    public void SameMoneyBlockCannotConfirmBoth()
    {
        OcrBlock[] blocks=[B("КАССОВЫЙ ЧЕК ПРИХОД",0,20,400), B("ИТ0Г",0,100,100,60,.55),
            B("НАЛОГИ НДС",0,115,300,20),B("ОПЛАТА: БЕЗНАЛИЧНЫМИ",0,130,300,60),B("100.00",400,115)];
        Assert.Same(blocks,TotalMarkerRecovery.RepairFiscalTotalBlocks(blocks));
        var rows=Prepare(blocks); Assert.Empty(Recovered(rows)); Assert.Empty(Items(rows));
    }

    [Fact]
    public void OverlappingPaymentLabel()
    {
        OcrBlock[] blocks=[B("КАССОВЫЙ ЧЕК ПРИХОД",0,20,400),B("ИТ0Г",0,100,100,60,.55),B("100.00",150,100),
            B("НАЛОГИ НДС",0,150,300,20),B("ОПЛАТА: БЕЗНАЛИЧНЫМИ",0,200,300,60),B("100.00",150,200)];
        Assert.Same(blocks,TotalMarkerRecovery.RepairFiscalTotalBlocks(blocks));
        Assert.Empty(Recovered(Prepare(blocks)));
    }

    [Fact]
    public void RepeatedFiscalMarker()
    {
        var blocks=Phone13();
        Assert.Empty(Recovered(Prepare(blocks.Append(blocks.Single(b=>b.Text=="ИТ0Г:..").CopyForProcessing()))));
    }

    [Fact]
    public void FastFoodWeakNameCannotBeUsedTwice()
    {
        OcrRow[] rows=[R(B("МЕСТО РАСЧЕТОВ БУРГЕР КИНГ",0,20,400)),R(B("КУРИНЫЙ С",0,100,200)),
            R(B("КУРИНЫЙ С",0,120,200)),R(B("ИТОГ 100.00",0,200)),R(B("ПРИХОД",0,250)),R(B("РН ККТ",0,300))];
        var weak=B("сыром",205,110,confidence:.55);
        Assert.Same(rows,WeakNameRecovery.RecoverFastFoodNames(rows,[weak]));
    }

    [Fact]
    public void PreserveValidNames()
    {
        foreach(var name in new[] {"ЛИМОН","ПАСТИЛА","ПЕЧЕНЬ","МОЛОЧКО","САЛЮТ","ЛЕНТЫ"})
        {
            string[] lines=["КАССОВЫЙ ЧЕК","ПРИХОД","НАИМЕНОВАНИЕ",$"{name} 1ШТ. X 100.00 100.00","ИТОГ 100.00"];
            var rows=lines.Select((s,i)=>R(B(s,0,20+i*60))).ToArray();
            var item=Assert.Single(Items(rows));
            Assert.Equal(name,item.Name); Assert.Equal(name,item.NameRaw); Assert.Equal(100d,item.Total);
        }
    }

    [Fact]
    public void AmbiguousFuzzyName()
    {
        Assert.Equal("САЛАР",ReceiptNameCorrector.FixName("САЛАР"));
        Assert.Equal("ЙОГУРТ",ReceiptNameCorrector.FixName("НОГУРТ"));
    }

    [Fact]
    public void HeaderTypo()
    {
        Assert.True(TotalMarkerRecovery.IsProductZoneHeader("НАИНЕНОВАНИЕ HAC KOL-BO ЦЕHA СТОИМОСТЬ"));
        Assert.True(TotalMarkerRecovery.IsProductZoneHeader("НАИМЕНОВАНИЕ ЦЕНА СТОИМОСТЬ"));
    }

    [Fact]
    public void FalseHeader()
    {
        foreach(var text in new[] {"НАИНЕНОВАНИЕ","НАИНЕНОВАНИЕ ЦЕНА","НАИНЕНОВАНИЕ ЦЕНА СТОИМОСТЬ 100.00",
            "ТОВАР НАИНЕНОВАНИЕ ЦЕНА СТОИМОСТЬ","НАMНЕНОВАНИЕ HAC ЦЕHA СТОИМОСТЬ","КЕИМЕНОВАНИЕ HAC KOL-BO ЦЕHA"})
            Assert.False(TotalMarkerRecovery.IsProductZoneHeader(text));
    }
}
