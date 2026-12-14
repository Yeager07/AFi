using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class OcrNormalizationContractTests
{
    private static OcrBlock B(string text, double x, double y) => new()
    {
        Text = text, Confidence = 1,
        BoundingBox = [new(x, y-2), new(x+10, y-2), new(x+10, y+2), new(x, y+2)]
    };
    private static OcrRow R(params (string Text, double X, double Y)[] values) => new()
    { Blocks = values.Select(v => B(v.Text, v.X, v.Y)).ToArray() };
    private static ReceiptItem? Parse(string text) => ProductRowParser.ParseProductRow(text);
    private static double? Total(IReadOnlyList<OcrRow> rows) => ReceiptTotalResolver.FindTotal(rows,
        ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
    // Воспроизводим x_min и y_center синтетических строк Python.
    private static OcrRow HeaderProduct(string name = "РИС КРУГЛОЗЕРНЫИ УВЕЛКА К/ НАС103",
        string price = "89.99", string title = "НАИМЕНОВАНИЕ", bool combined = false,
        string? lastPrice = null, double nameY = 806)
    {
        var values = new List<(string Text, double X, double Y)>
        {
            (name,350,nameY), (title,351,791), ("HAC",522,792),
            ("КОЛ-ВО",572,791), ("ЦЕHA",643,792), ("СТОИМОСТЬ",693,792)
        };
        if (combined) values.Add(("1.000UT. X " + price,573,807));
        else { values.Add(("1.000ШТ. X",573,807)); values.Add((price,655,807)); }
        values.Add((lastPrice ?? price,719,807));
        return R(values.OrderBy(v => v.X).ToArray());
    }

    [Fact]
    public void ContextualPhrases()
    {
        foreach (var (raw, expected) in new[] { ("ФАРИ КЛАССИЧЕСКИЙ", "ФАРШ КЛАССИЧЕСКИЙ"), ("БАТОН НОЛОЧНЫЙ", "БАТОН МОЛОЧНЫЙ"), ("СИР ТИЛЬЗИТЕР", "СЫР ТИЛЬЗИТЕР"), ("ОСВЕХАМЦИЕ ЛЕДЕНЦИ", "ОСВЕЖАЮЩИЕ ЛЕДЕНЦЫ"), ("РИС КРУГЛОЗЕРНЫИ", "РИС КРУГЛОЗЕРНЫЙ"), ("КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТИИ", "КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫЙ") })
            Assert.Equal(expected, ReceiptNameCorrector.FixName(raw));
    }

    [Fact]
    public void MixedScriptAndBrand()
    {
        foreach (var raw in new[] { "COYC ШPИPA4A", "COYС ШPИPA4A" })
            Assert.Equal("СОУС ШРИРАЧА LUCKY TIGER", ReceiptNameCorrector.FixName(raw + " LUCKY TIGER"));
        Assert.Equal("TWIX LOVE IS", ReceiptNameCorrector.FixName("TWIX LOVE IS"));
    }

    [Fact]
    public void ContextNotGlobal()
    {
        foreach (var raw in new[] { "ФАРИ", "СИР", "БОМ" })
            Assert.Equal(raw, ReceiptNameCorrector.FixName(raw));
    }

    [Fact]
    public void MarkingSuffix()
    {
        foreach (var suffix in new[] { "[H+] 9524", "[M] 9209", "[M1+]4708", "[1+]4708" })
            Assert.Equal("СЫР ТИЛЬЗИТЕР 400Г", ReceiptNameCorrector.FixName("СЫР ТИЛЬЗИТЕР 400Г " + suffix));
    }

    [Fact]
    public void PreserveOtherCodes()
    {
        foreach (var raw in new[] { "СЫР 400Г 9524", "СЫР [XL] 9524", "СЫР [H+] 95245", "СЫР [H+] 9524 400Г" })
            Assert.Equal(raw, ReceiptNameCorrector.FixName(raw));
    }

    [Fact]
    public void PreserveMacaroniPhrase()
    {
        Assert.Equal("МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА", ReceiptNameCorrector.FixName("МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА"));
    }

    [Fact]
    public void RawAndFinancialFields()
    {
        var item = Parse("СИР ТИЛЬЗИТЕР 400Г [H+] 9524 1.000ШТ. X 349.99 349.99");
        Assert.NotNull(item);
        Assert.Equal("СИР ТИЛЬЗИТЕР 400Г [H+] 9524", item.NameRaw);
        Assert.Equal("СЫР ТИЛЬЗИТЕР 400Г", item.Name);
        Assert.Equal(1d, item.Quantity); Assert.Equal(349.99, item.Price); Assert.Equal(349.99, item.Total);
    }

    [Fact]
    public void HeaderAndFirstProduct()
    {
        var rows = MergedRowSplitter.SplitMergedProductRows([HeaderProduct(), R(("ИТОГ:",350,830),("89.99",719,830))], Parse);
        Assert.Equal(3, rows.Count);
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows));
        Assert.StartsWith("РИС", item.Name); Assert.Equal(89.99, item.Total);
    }

    [Fact]
    public void CombinedQuantityPriceAndTypo()
    {
        var rows = MergedRowSplitter.SplitHeaderProductRow(HeaderProduct("МИНИ-КЕКСЫ ИБИЛЕЙНОЕ С КУС НДС226", "139.99", "НАЙМЕНОВАНИЕ", true), Parse);
        Assert.Equal(2, rows.Count);
        Assert.Equal(139.99, Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows)).Total);
    }

    [Fact]
    public void OrdinaryHeader()
    {
        var row = R(("НАИМЕНОВАНИЕ",350,791),("КОЛ-ВО",572,791),("ЦЕНА",643,792),("СТОИМОСТЬ",693,792));
        Assert.Same(row, Assert.Single(MergedRowSplitter.SplitHeaderProductRow(row, Parse)));
    }

    [Fact]
    public void InconsistentPrice()
    {
        var row = HeaderProduct(lastPrice: "90.99");
        Assert.Same(row, Assert.Single(MergedRowSplitter.SplitHeaderProductRow(row, Parse)));
    }

    [Fact]
    public void BadGeometry()
    {
        var row = HeaderProduct(nameY: 780);
        Assert.Same(row, Assert.Single(MergedRowSplitter.SplitHeaderProductRow(row, Parse)));
    }

    [Fact]
    public void TransferInInterface()
    {
        Assert.Equal(ReceiptType.Products, ReceiptClassifier.Classify([R(("КАССОВЫЙ ЧЕК ПРИХОД",350,760)), HeaderProduct(), R(("ИТОГ:",350,830),("89.99",719,830)), R(("ПереводАришке",350,900))]));
        Assert.Equal(ReceiptType.Transfer, ReceiptClassifier.Classify([R(("Сумма перевода",350,760)),R(("500.00",350,780))]));
    }

    [Fact]
    public void TotalWithTaxAndPayment()
    {
        var total = R(("ИТОГ:",350,830),("ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10",350,840),("1969.76",719,830),(".147.25",719,840));
        var payment = R(("ОПЛАТА: БЕЗНАЛИЧНЫМИ..",350,870),("..1969.76",719,870));
        Assert.Equal(1969.76, Total([total,payment])); Assert.Null(Total([total]));
    }

    [Fact]
    public void TaxNotConfusedWithPayment()
    {
        var total = R(("ИТОГ:",350,830),("ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10",350,840),("1969.76",719,830),(".147.25",719,840));
        var payment = R(("ОПЛАТА: БЕЗНАЛИЧНЫМИ..",350,870),("СУММА НДС",350,875),("..147.25",719,870));
        Assert.Null(Total([total,payment]));
    }
}
