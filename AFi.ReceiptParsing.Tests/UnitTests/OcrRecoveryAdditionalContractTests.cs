using System.Globalization;
using System.Text.Json;
using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using AFi.ReceiptParsing.Serialization;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrRecoveryAdditionalContractTests
{
    // Обезличенные исходные блоки Python; координаты имеют целочисленную семантику.
    private static OcrBlock[] Read(string source) => source.Split('\n').Select(line =>
    {
        var f = line.TrimEnd('\r').Split('|');
        var p = f[2].Split(' ').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        return new OcrBlock { Text=f[0], Confidence=double.Parse(f[1], CultureInfo.InvariantCulture),
            BoundingBox=[new(p[0],p[1]),new(p[2],p[3]),new(p[4],p[5]),new(p[6],p[7])], IntegerCoordinateMask=255 };
    }).ToArray();
    private static IReadOnlyList<OcrRow> Prepare(OcrBlock[] blocks) => ReceiptParsingPipeline.Prepare(blocks);
    private static IReadOnlyList<ReceiptItem> Items(IReadOnlyList<OcrRow> rows) => ReceiptParsingPipeline.ParseStructuredItems(rows);
    private static double? Total(IReadOnlyList<OcrRow> rows) => ReceiptTotalResolver.FindTotal(rows,
        ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
    private static double Y(OcrBlock b) => b.BoundingBox.Average(p=>p.Y);
    private static OcrBlock Changed(OcrBlock b, string? text=null, double dx=0) => new()
    { Text=text??b.Text, Confidence=b.Confidence, IntegerCoordinateMask=b.IntegerCoordinateMask,
        BoundingBox=b.BoundingBox.Select(p=>new OcrPoint(p.X+dx,p.Y)).ToArray() };
    private static string Json<T>(T value) => JsonSerializer.Serialize(value,ReceiptJson.CreateOptions());
    private static IEnumerable<OcrBlock> Recovered(IReadOnlyList<OcrRow> rows) => rows.SelectMany(r=>r.Blocks).Where(b=>b.MarkerRecovered);

    private static OcrBlock[] MagnitHeader() => Read("""
        M|0.9875653386116028|659 570 771 570 771 667 659 667
        МАГНИТ|0.7823596596717834|785 578 1157 594 1153 678 781 662
        LEHA|0.5909087657928467|337 675 459 682 455 751 333 744
        ЦЕНА СО СКИДКОЙ|0.7885080575942993|517 686 908 704 905 767 514 749
        KOL-BO|0.5868384838104248|960 707 1117 714 1115 773 958 767
        ИТОГ|0.7645276188850403|1346 707 1466 702 1468 772 1348 776
        МИRЕ ТОРТ ПлОиБИРНыЙ 0,75КГ КОРрЕКССХЛЕБПРОН|0.713911771774292|335 742 1470 764 1469 849 333 827
        729.90|0.9855006337165833|346 812 508 816 506 882 344 878
        729.99|0.9722109436988831|697 822 856 828 853 894 694 888
        1WT.|0.8711360692977905|1080 834 1185 834 1185 901 1080 901
        729.99|0.9628645777702332|1297 831 1462 821 1466 887 1301 898
        ИТО|0.5132339000701904|348 895 525 901 523 966 346 960
        729.99|0.9854938387870789|1128 921 1431 902 1435 969 1132 988
        БЕЗНАЛИНЫМИ|0.6880694031715393|349 960 656 970 654 1030 347 1020
        729.99|0.9186405539512634|792 972 954 978 952 1040 790 1034
        ПРИХОД|0.8874800801277161|355 1417 511 1413 513 1475 357 1479
        0H KKT 00000000000000|0.9377538561820984|358 1541 877 1522 880 1587 360 1606
        PH KKT 0000000000000000|0.8759719729423523|363 1776 929 1755 932 1847 366 1868
        """);

    private static OcrBlock[] MagnitWeak() => Read("""
        ЦЕНА СО СКИДКОЙ КОЛ-ВО|0.8286014795303345|518 685 1119 711 1116 776 515 750
        ИТОГ|0.6799842119216919|1347 706 1466 703 1467 773 1349 776
        МИRЕ! ТОРТ ПЛОМБИРНЫЙ 0,75КГ КОРРЕКССХЛЕБПРОМ|0.7344300746917725|335 742 1471 764 1470 848 333 826
        729.90|0.9786889553070068|345 812 508 816 506 882 343 878
        729.99|0.9417595863342285|697 821 857 826 854 895 695 890
        1WT.|0.8781924247741699|1080 834 1189 834 1189 901 1080 901
        729.99|0.9838104248046875|1296 830 1463 819 1467 888 1300 899
        ИТО|0.5510892868041992|348 895 526 901 524 966 346 960
        729.99|0.989393413066864|1129 921 1430 902 1434 969 1133 988
        БЕЗНАЛИНЫМИ|0.7030551433563232|348 959 657 969 655 1031 346 1021
        729.99|0.8809410929679871|791 971 951 977 949 1039 789 1033
        ПРИХОД|0.8992236256599426|354 1415 513 1411 515 1476 356 1480
        0H KKT 00000000000000|0.9541723132133484|358 1540 878 1522 881 1586 360 1604
        PH KKT 0000000000000000|0.9137678742408752|365 1778 928 1757 931 1845 368 1866
        """);

    private static OcrBlock[] DiscountPhone() => Read("""
        EHA|0.9200780987739563|355 738 447 741 446 789 353 786
        KOL-80|0.6700267195701599|830 736 954 732 956 780 831 784
        ИТОГ|0.7022759318351746|1133 729 1218 726 1220 776 1134 779
        ЦЕНА СО СКИДКОЙ|0.8623540997505188|487 742 786 735 787 787 488 794
        2947 БURМ Н8П ЗНЕРГЕТ ОРИГИНАЛЬНЫЙ П.449Л М6|0.6340525150299072|350 784 1226 770 1227 831 351 846
        1OT.|0.5217567086219788|930 826 1012 826 1012 877 930 877
        129.99|0.9353001713752747|1102 824 1226 820 1228 871 1103 875
        136.99|0.9969078898429871|356 837 482 837 482 889 356 889
        129.99|0.9791800379753113|624 835 749 830 751 882 626 887
        .0.0|0.9634473919868469|1138 934 1234 934 1234 984 1138 984
        баланс бонусов|0.5982247591018677|356 958 636 953 637 997 357 1002
        7.00|0.9760386347770691|1147 995 1239 995 1239 1048 1147 1048
        Скидка по Карте Магнит|0.7747130990028381|355 1019 788 1011 789 1059 356 1067
        136.99|0.9438624382019043|1112 1045 1238 1041 1240 1093 1113 1097
        МТОГ 6Е3 СКИДОК|0.7844974398612976|354 1068 658 1062 659 1112 355 1117
        7.00|0.9799376130104065|1056 1096 1220 1092 1221 1143 1057 1146
        CKИДKA|0.46263745427131653|353 1118 597 1115 598 1161 354 1164
        129.90|0.9368593096733093|982 1148 1219 1140 1221 1189 983 1197
        MTOF|0.5919346809387207|351 1164 528 1161 529 1210 352 1213
        БЕЗНАЛИЧЫМИ|0.6667340993881226|353 1212 603 1208 604 1259 354 1263
        129.99|0.924767792224884|710 1203 836 1198 838 1253 713 1259
        ПPИХОД|0.5448346734046936|358 1587 485 1582 487 1637 360 1642
        N KKT 11111111111111|0.9249367713928223|361 1693 786 1675 788 1727 363 1745
        PH KKT 1111111111111111|0.8184956312179565|352 1908 832 1887 834 1942 354 1963
        """);

    private static OcrBlock[] Monetka16() => Read("""
        КАССОВЫИ ЧЕК ПРИХОД|0.8412203788757324|732 374 1035 374 1035 411 732 411
        0EK: 000.00.00|0.8898957967758179|380 412 611 410 612 451 381 453
        НАИНЕНОВАНИЕ|0.7110276818275452|380 455 579 452 579 490 381 493
        HAC|0.9398383498191833|809 449 867 449 867 491 809 491
        KOL-BO|0.6279563307762146|937 449 1039 449 1039 489 937 489
        ЦЕHA|0.6170318722724915|1109 449 1178 449 1178 488 1109 488
        СТОИМОСТЬ|0.8342670202255249|1232 449 1378 447 1379 486 1233 488
        МИНИ-КЕКСИ ЮБИЛЕИНОЕ С КУС НДС22|0.6190217137336731|382 494 918 491 919 528 382 531
        1.000ШT. X|0.8210796117782593|938 491 1100 489 1101 525 939 527
        139.99|0.9920356273651123|1128 490 1224 488 1225 525 1129 527
        139.99|0.9868089556694031|1285 489 1379 489 1379 526 1285 526
        КРУПА ГРЕЧНЕВАЯ ЯДРИЦА УВЕ НДС1О|0.8687995672225952|382 533 917 529 918 569 383 573
        1.000WT. X|0.839168906211853|936 530 1101 528 1102 566 937 568
        69.99|0.9118292927742004|1142 529 1226 529 1226 566 1142 566
        69.99|0.9980459213256836|1297 528 1380 528 1380 567 1297 567
        |0|905 538 946 538 946 560 905 560
        РИС КРУГЛОЗЕРНЫИ УВЕЛКА К/ НДС10%|0.8780051469802856|383 573 919 570 920 610 383 613
        1.000ШT. X|0.8229179382324219|935 571 1102 569 1103 607 936 609
        89.99|0.9929930567741394|1141 568 1226 568 1226 608 1141 608
        89.99|0.9790835380554199|1297 567 1380 567 1380 606 1297 606
        |0|904 579 948 579 948 602 904 602
        МАКАРОННИЕ ИЗДЕЛИЯ МАКФЙ В НДС10%|0.8096663951873779|384 613 920 611 920 652 384 654
        1.000ШТ.X|0.8397391438484192|935 611 1102 609 1103 647 936 649
        69.99|0.9978855848312378|1141 608 1226 608 1226 648 1141 648
        69.99|0.992919921875|1295 607 1380 605 1381 646 1296 648
        |0|907 619 947 619 947 642 907 642
        СИР ТИЛЬЗИТЕР 45& 200Г. БЕ НДС10% 1.00ОШТ. Х|0.8504558801651001|385 652 1104 650 1104 691 385 693
        189.99|0.9685370326042175|1130 651 1226 651 1226 687 1130 687
        189.99|0.997668445110321|1283 647 1380 645 1381 685 1284 687
        [N+] 3806|0.8811268210411072|389 693 540 693 540 732 389 732
        СОСИСКИ СЛИВОЧНЫЕ ГОСТ ЛОТ НДСТОЪ|0.8456553220748901|389 734 917 733 917 771 389 772
        1.000Wr. X|0.8023822903633118|942 734 1101 732 1102 767 943 769
        119.99|0.9139689803123474|1128 731 1224 729 1225 766 1129 768
        119.99|0.9744269847869873|1282 728 1379 726 1380 763 1283 765
        БАНАНЫ ЭКВАДОР, КГ|0.8792150020599365|392 775 684 775 684 812 392 812
        HAC228|0.9584682583808899|817 774 920 774 920 813 817 813
        1.418KΓ X|0.8605358600616455|942 775 1086 772 1087 808 943 812
        139.99|0.9716045260429382|1129 770 1224 770 1224 807 1129 807
        198.51|0.9942473769187927|1283 768 1378 766 1379 803 1284 806
        ЯЙЦО КУРИНОЕ С1/СО УПАК. 1 НДС10%|0.9396005272865295|392 819 919 816 920 857 392 860
        1.00ОШТ. X|0.8372114300727844|942 818 1101 816 1102 851 943 854
        129.99|0.9967741966247559|1129 815 1224 813 1225 850 1130 853
        129.99|0.997823178768158|1283 813 1376 809 1378 846 1284 850
        ХОТСТЕРЫ 25ОГ. ГОРЯЧАЯ ШТУ НДС10%|0.9405109286308289|394 858 921 857 921 895 394 896
        1.000ШТ. X|0.8156391978263855|941 858 1102 854 1103 889 942 893
        159.99|0.9959654808044434|1130 854 1224 851 1225 888 1131 891
        159.99|0.9919271469116211|1283 850 1377 847 1378 885 1284 888
        ЧЕБУПИЦЦА ПЕЛПЕРОНИ 25ОГ. НДС10%|0.8974546790122986|396 899 922 896 923 934 396 938
        1.000ШГ.X|0.8557631373405457|943 898 1102 894 1103 928 944 932
        159.99|0.9966976642608643|1130 893 1223 890 1224 927 1131 930
        159.99|0.9906956553459167|1283 890 1376 887 1377 923 1284 926
        1.000ШТ. X|0.8589064478874207|941 936 1101 932 1102 967 942 971
        79.99|0.9975768327713013|1143 930 1225 930 1225 968 1143 968
        79.99|0.9888827204704285|1296 928 1377 925 1378 962 1297 965
        КУКУРУЗА СЛАДКАЯ ПРАВИЛЬНО НДС22Ъ|0.9417916536331177|397 940 957 935 957 972 397 977
        [M+] 8645|0.9108840227127075|400 979 552 979 552 1017 400 1017
         1.000ШT.X|0.8287800550460815|908 1013 1102 1009 1103 1045 908 1048
        94.99|0.9891229867935181|1141 1009 1224 1005 1226 1042 1142 1046
        94.99|0.988032341003418|1293 1005 1377 1002 1378 1039 1294 1042
        МОГУРТ ПИТЬЕВОЙ ПЕЧЕНАЯ ГР НДСТ0%|0.7752977013587952|401 1020 926 1011 927 1049 402 1057
        [M+] 8351|0.940575897693634|403 1057 554 1053 554 1092 404 1096
        1.000ШТ. X|0.8297640681266785|941 1089 1104 1086 1105 1121 942 1124
        94.99|0.9117341041564941|1141 1085 1225 1082 1226 1120 1142 1122
        94.99|0.9938286542892456|1294 1082 1378 1079 1379 1117 1295 1119
        МОГУРТ ПИТЬЕВОЙ ИРЕИТСКИЙ НДСТО%|0.827740490436554|404 1098 926 1088 927 1126 405 1136
        [M+] 5479|0.9076388478279114|406 1137 556 1134 556 1170 407 1173
        .1598.39|0.9828230142593384|1253 1160 1378 1157 1379 1192 1254 1195
        ИТОГ:...|0.8502329587936401|403 1175 539 1172 540 1210 404 1213
        .107.26|0.998391330242157|1263 1197 1379 1194 1380 1230 1264 1233
        ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10...|0.9252224564552307|406 1214 904 1201 905 1238 407 1251
        ..75.46|0.9397116303443909|1261 1239 1381 1239 1381 1274 1261 1274
        СУММА НДС 22%...|0.8314400911331177|660 1251 903 1244 904 1281 661 1288
        .1598.39|0.9914029240608215|1256 1275 1381 1275 1381 1310 1256 1310
        ОПЛАТА: БЕЗНАЛИЧНЫМИ....|0.9465815424919128|409 1296 784 1286 785 1320 410 1330
        XX******XXX*****X**XX**X**X*XX******X***|0.3753328323364258|412 1332 1381 1310 1382 1343 413 1365
        PH KKT:0000000000000000 0H KKT:00000000000|0.9784941077232361|720 2031 1361 2008 1362 2045 721 2068
        """);

    [Fact]
    public void PhoneMonetka16()
    {
        var rows=Prepare(Monetka16()); var items=Items(rows);
        Assert.Equal(13,items.Count); Assert.Equal(1598.39,Total(rows));
        Assert.Equal(1598.39m,items.Sum(i=>(decimal)i.Total));
        Assert.Equal(new[]{139.99,69.99,89.99,69.99,189.99,119.99,198.51,129.99,159.99,159.99,79.99,94.99,94.99},items.Select(i=>i.Total).ToArray());
        Assert.Equal(1.418,items[6].Quantity); Assert.Equal(139.99,items[6].Price);
        Assert.All(items,i=>{Assert.NotEqual("Чек",i.Name); Assert.NotEqual("Товар",i.Name);});
    }

    [Fact]
    public void PhoneMagnit1()
    {
        var rows=Prepare(MagnitHeader()); var item=Assert.Single(Items(rows));
        Assert.Contains("ТОРТ ПЛОМБИРНЫЙ",item.Name); Assert.Contains("ПлОиБИРНыЙ",item.NameRaw);
        Assert.Equal(729.99,item.Total); Assert.Equal(729.99,Total(rows));
    }

    [Fact]
    public void RecalculateMetadataForRealReceipt()
    {
        var blocks=MagnitWeak(); var original=Prepare(blocks); var expected=Json(Items(original));
        var b=blocks[0]; var fake=new ReceiptItem{Name="Товар",NameRaw="Товар",Quantity=1,Price=999,Total=999};
        blocks[0]=new OcrBlock{Text=b.Text,Confidence=b.Confidence,BoundingBox=b.BoundingBox, IntegerCoordinateMask=b.IntegerCoordinateMask,
            MarkerRecovered=true,ConfirmedTotal=999,WeakTableCandidates=[],OrderFormItems=[fake],
            DiscountConfirmation=new DiscountConfirmation(fake,"ИТОГ"),PurchaseNameRaw="Неисходное название"};
        var actual=Prepare(blocks);
        Assert.Equal(original.Count,actual.Count);
        for(int i=0;i<original.Count;i++)
        {
            Assert.Equal(original[i].Blocks.Count,actual[i].Blocks.Count);
            for(int j=0;j<original[i].Blocks.Count;j++)
            {
                var e=original[i].Blocks[j]; var a=actual[i].Blocks[j];
                Assert.Equal(e.Text,a.Text); Assert.Equal(e.Confidence,a.Confidence); Assert.Equal(e.BoundingBox,a.BoundingBox);
                Assert.Equal(e.TextRaw,a.TextRaw); Assert.Equal(e.MarkerRecovered,a.MarkerRecovered); Assert.Equal(e.ConfirmedTotal,a.ConfirmedTotal);
                Assert.Equal(e.HeaderRecovered,a.HeaderRecovered); Assert.Equal(e.NameRecovered,a.NameRecovered); Assert.Equal(e.PurchaseNameRaw,a.PurchaseNameRaw);
                Assert.Equal(e.LogicalXMin,a.LogicalXMin); Assert.Equal(Json(e.WeakTableCandidates),Json(a.WeakTableCandidates));
                Assert.Equal(Json(e.OrderFormItems),Json(a.OrderFormItems)); Assert.Equal(Json(e.DiscountConfirmation),Json(a.DiscountConfirmation));
            }
        }
        Assert.Equal(expected,Json(Items(actual))); Assert.Equal(729.99,Total(actual));
        Assert.True(blocks[0].MarkerRecovered); Assert.Equal(999d,blocks[0].ConfirmedTotal);
    }

    [Fact]
    public void WeakTotalPaymentOverlappingLabel()
    {
        var blocks=MagnitWeak(); var pay=blocks.Where(b=>b.Text=="729.99").MaxBy(Y)!;
        blocks[Array.IndexOf(blocks,pay)]=Changed(pay,dx:-270);
        var repaired=TotalMarkerRecovery.RepairWeakTotalBlocks(blocks);
        Assert.Equal(blocks.Length,repaired.Count);
        for(int i=0;i<blocks.Length;i++) Assert.Same(blocks[i],repaired[i]);
        Assert.Empty(Recovered(Prepare(blocks)));
    }

    [Fact]
    public void RepeatedWeakTotalMarker()
    {
        var blocks=MagnitWeak(); var marker=Assert.Single(blocks,b=>b.Text=="ИТО");
        Assert.Empty(Recovered(Prepare(blocks.Append(Changed(marker)).ToArray())));
    }

    [Fact]
    public void MatchingButConflictingDiscountTotalAndPayment()
    {
        var blocks=DiscountPhone().Select(b=>b.Text=="129.90"||(b.Text=="129.99"&&Y(b)>1200)?Changed(b,"139.99"):b).ToArray();
        Assert.Null(DiscountTotalRecovery.RecoverDiscountTotal(blocks));
        Assert.Empty(Items(Prepare(blocks)));
    }
}
