using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class ProductArithmeticContractTests
{
    // Python передаёт готовые строки без координат. Одинаковые прямоугольники
    // не дают геометрического подтверждения разделения или склейки строк.
    private static OcrRow[] Rows(params string[][] lines) => lines.Select(line => new OcrRow
    {
        Blocks = line.Select(text => new OcrBlock { Text = text, Confidence = 1,
            BoundingBox = [new(0,0), new(10,0), new(10,10), new(0,10)] }).ToArray()
    }).ToArray();
    private static OcrRow[] Lines(params string[] lines) => Rows(lines.Select(s => new[] { s }).ToArray());
    private static IReadOnlyList<ReceiptItem> Items(IReadOnlyList<OcrRow> rows) => ReceiptParsingPipeline.ParseStructuredItems(rows);
    private static double? Total(IReadOnlyList<OcrRow> rows) => ReceiptTotalResolver.FindTotal(rows,
        ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
    // Метрики из Python test_parser.py — только тестовые оракулы, не API ядра.
    private static int Warnings(IEnumerable<ReceiptItem> items) => items.Count(i => Math.Abs(i.Quantity*i.Price-i.Total) > .01+1e-8);
    private static decimal D(double value) => decimal.Parse(value.ToString("R", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);
    private static (decimal Sum, decimal InternalDiff, bool InternalWarning, decimal? CalculatedDiff) Metrics(IReadOnlyList<ReceiptItem> items, double? total)
    {
        var raw = items.Sum(i => D(i.Quantity)*D(i.Price));
        var diff = raw-items.Sum(i => D(i.Total));
        return (Math.Round(raw,2,MidpointRounding.ToEven), Math.Round(diff,2,MidpointRounding.ToEven), items.Count>0 && Math.Abs(diff)>=.01m,
            total.HasValue ? Math.Round(raw-D(total.Value),2,MidpointRounding.ToEven) : null);
    }
    [Fact]
    public void Monetka15()
    {
        var rows=Rows(
            ["000 \"ДИОНИС", "-", "2\""],
            ["620078, Г. ЕКАТЕРИНБУРГ,", "yn.", "МАЛЫШЕВА, Д. 156, ПОМЕЦ. 1"],
            ["КАССОВЫЙ ЧЕК П", "ПРИХОД"], ["4EK: 102.92.109"],
            ["НАИМЕНОВАНИЕ", "HAC", "КОЛ-ВО", "ЦЕHA", "СТОИМОСТЬ"],
            ["ПЕВРОВЫЙ ЛИСТ ПП 10Г. ПРИ НДС22%", "1.000ШТ. X", "49.99", "49.99"], ["[h+] 3022"],
            ["МЕРМЕЛАД ЧУПА ЧУПС РОЛПСИ НДС22Ъ", "1.000ШТ. X", "139.99", "139.99"], ["[N+] 1887"],
            ["ПЕЧЕНЬЕ ПОСИДЕЛКМНО ОВСЯНО НДС22%", "1.000ШГ. X", "89.99", "89.39"],
            ["БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10%", "1.00ОШТ. X", "74.99", "74.39"],
            ["МЕКАРОННИЕ ИЗДЕЛИЯ МАКФЙ В НДС10%", "1.000ШТ. X", "69.99", "69.9"],
            ["ПЕЧЕНЬЕ ЧОКО БОМ К/У 45Г. НДС22%", "2.00ОШТ. X", "44.99", "63.95"],
            ["СГУРТ ПИТЬЕВОЙ ИРБИТСКИЙ НДС10%", "1.00ОШТ. X", "94.99", "94.39"], ["[H+] 4282"],
            ["ИСГУРТ ПИТЬЕВОЙ КЛУБНИКА 2 НДС10%", "1.000ШТ. X", "94.99", "94.5"], ["[M+] 8108"],
            ["ХОТСТЕРЫ 25ОГ. ГОРЯЧАЯ ШТУ НДС10%", "1.000ШT. X", "159.99", "154.1"],
            ["ЧЕБУПИЦЦА ПЕППЕРОНИ 25ОГ.", "HAC10%", "1.000ШТ. X", "159.99", "159.89"],
            ["ФЕРШ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10%", "1.00ОШТ. X", "199.99", "199.99"],
            ["СОСИСКИ ПОДКОПЧЕННЫЕ С БЕК НДС1О%", "1.000ШТ. X", "169.99", "169.99"],
            ["СНР ТИЛЬЗИТЕР 45 200Г. БЕ НДС10%", "1.000ШT. X", "189.99", "189.40"], ["[M+] 7121"],
            [".1584.86"], ["ВКЛЮЧАЯ НАЛОГИ: СУММА НДС 10Ъ....", ".110.44"], ["CУMHA HDC 22%..", "..66.71"],
            ["СГЛАТА: БЕЗНАЛИЧНИМИ......", "1584.86"], ["СКИДКА: ОТ 2 ШГ ИУЧНЫЕ КОНДИТЕРСКИЕ ИЗДЕЛИЯ.", "..30.00"], ["CYММА СКИДОК:...", "..30.00"]);
        var items=Items(rows); Assert.Equal(1584.86,Total(rows)); Assert.Equal(13,items.Count);
        Assert.Equal(new double[]{1,1,1,1,1,2,1,1,1,1,1,1,1},items.Select(i=>i.Quantity));
        Assert.Equal(0,Warnings(items)); Assert.Equal(1584.86m,Metrics(items,1584.86).Sum);
        Assert.False(Metrics(items,1584.86).InternalWarning);
        Assert.Equal(63.95,items[5].AdditionalFields!["total_raw"].GetDouble()); Assert.Equal(89.98,items[5].Total);
    }
    [Fact]
    public void Monetka5TaxNotProduct()
    {
        var rows=Rows(["000 \"ДИОНИС - 2\""], ["КАССОВИИ ЧЕК ПРИХОД"], ["4EK: 102.110.65"], ["HAC", "КОЛ-BО", "ЦЕHA", "СТОИМОСТЬ"],
            ["МОГУРТ ПИТЬЕОДИ ИРБИТСКИЙ", "HAC10", "1.000T. X", "94.99", "94.99"], ["(+] 0510"],
            ["МИНИ КРУАССАНЫ С КРЕМОМ ВА НАСТО", "1.000UT. X", "159.99", "159.99"],
            ["ЬАТОН МОЛОЧНЫЙ НАРЕЗКЯ П/П НАСТ0В", "1.000UT.X", "74.99", "74.99"],
            ["МАКАРОНННЕ ИЗДЕРИЯ МАКОЙ В НАС10В", "1.000UT. X", "69.99", "69.99"],
            ["ЯЦО КУРИНОЕ СТ/СО УПАК. 1 НДСТ08", "1.000UT. X 139.99", "139.99"], ["..539.95"],
            ["ВАПИЧАЯ НАЛОГИ: СУММА НДС 10В...", "..49.09"], ["ОПЛАТА: БЕЗНАЛИЧНЫМИ...*.", "..539.95"]);
        var items=Items(rows); Assert.Equal(5,items.Count); Assert.Equal(539.95,Total(rows)); Assert.Equal(539.95m,Metrics(items,539.95).Sum);
    }
    [Fact]
    public void Monetka7Unresolved()
    {
        var rows=Rows(["19:42", "463"], ["AFi"], ["Фото чека"], ["Добавить операцию"], ["Последние операции", "Выбрать"],
            ["000 \"ДИОНИС - 2\""], ["620078, Г. ЕКАТЕРИНБУРГ. УЛ. МАЛЫШЕВА. А. 156, ПОМЕЦ. 1"], ["4EK: 101.73.189", "КАССОВЫЙ ЧЕК ПРИХОД"],
            ["НАИМЕНОВАНИЕ", "HAC", "КОЛ-ВО", "ЦЕHA", "СТОИМОСТЬ"],
            ["РИС КРУГЛОЗЕРНИ УВЕЛКА К/ НДС103", "КРУПА ГРЕЧНЕВАЯ ЯДРИЦА УВЕ НДС10Ъ", "1.000ШТ.X", "1.000ШТ. X", "89.99", "69.99", "89.99", "69.99"],
            ["МАКАРОННЫЕ ИЗДЕЛИЯ МАКФА В НДС10", "БАТОН МОЛОЧНЫИ НАРЕЗКА П/П НДС10", "1.000ШТ.X", "1.000UT.X", "74.99", "69.99", "74.99", "69.99"],
            ["ЯИЦО КУРИНОЕ С1/СО УПАК. 1 НДС10", "1.000ШТ. X", "119.99", "119.99"],
            ["КОЛБАСА СЕРВЕЛАТ ЗЕРНИСТЫИ НДС10", "ЯБЛОКО ГОЛДЕН, КГ", "HAC10%", "1.000UT.X", "0.958KG X", "159.99", "149.99", "159.99", "143.69"],
            ["ФАРИ КЛАССИЧЕСКИЙ ОХЛ. ЛОТ НДС10Е", "1.000ШТ.X", "199.99", "199.99"],
            ["СМЕСЬ МАГГИ НА ВТОРОЕ НЕЖН НДС22%", "ИТОГ:.", "1.000ШТ.X", "84.99", "1013.61", "84.99"],
            ["ВКЛНЧАЯ НАЛОГИ: СУМНА НДС 10г.", ".84.41"], ["ОПЛАТА: БЕЗНАЛИЧНЫМИ..", "СУМНА НAС 223.", ".1013.61", ".15.33"]);
        var items=Items(rows); Assert.Equal(3,Warnings(items)); Assert.True(Metrics(items,null).InternalWarning);
    }
    [Fact]
    public void PieceQuantityNotInferredFromDiscount()
    {
        var item=ProductRowParser.ParseProductRow("ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00"); Assert.NotNull(item);
        Assert.Equal((1d,100d,90d),(item.Quantity,item.Price,item.Total)); Assert.Equal(1,Warnings([item]));
    }
    [Fact]
    public void WeightQuantityUnchanged()
    {
        var item=ProductRowParser.ParseProductRow("БАНАНЫ НДС22% 1.258КГ X 139.99 176.11"); Assert.NotNull(item);
        Assert.Equal((1.258,139.99,176.11),(item.Quantity,item.Price,item.Total));
    }
    [Fact]
    public void ConfirmedDiscountNotOverwritten()
    {
        var rows=Lines("НАИМЕНОВАНИЕ", "ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00", "90.00", "ВКЛЮЧАЯ НАЛОГИ", "ОПЛАТА: БЕЗНАЛИЧНЫМИ 90.00");
        var item=Assert.Single(Items(rows)); Assert.Equal(90d,Total(rows)); Assert.Equal(90d,item.Total);
        Assert.False(item.AdditionalFields?.ContainsKey("total_raw") ?? false); Assert.True(Metrics([item],90).InternalWarning);
    }
    [Fact]
    public void PaymentWithoutCorroboration()
    {
        var rows=Lines("НАИМЕНОВАНИЕ", "ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00", "ВКЛЮЧАЯ НАЛОГИ", "ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00");
        Assert.Null(Total(rows)); Assert.Equal(90d,Assert.Single(Items(rows)).Total);
    }
    [Fact]
    public void MixedPaymentRejected()
    {
        Assert.Null(Total(Lines("НАИМЕНОВАНИЕ", "100.00", "ВКЛЮЧАЯ НАЛОГИ", "ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00", "НАЛИЧНЫМИ 20.00")));
    }
    [Fact]
    public void ExplicitTotalPriority()
    {
        var rows=Lines("НАИМЕНОВАНИЕ", "ПЕЧЕНЬЕ НДС22% 1.000ШТ. X 100.00 90.00", "ИТОГ 90.00", "100.00", "ВКЛЮЧАЯ НАЛОГИ", "ОПЛАТА: БЕЗНАЛИЧНЫМИ 100.00");
        Assert.Equal(90d,Total(rows)); Assert.Empty(Items(rows));
    }
    [Fact]
    public void InternalWarningWithoutTotal()
    {
        var m=Metrics([new ReceiptItem { Name="Товар",NameRaw="Товар",Quantity=1,Price=100,Total=90 }],null);
        Assert.True(m.InternalWarning); Assert.Equal(10m,m.InternalDiff); Assert.Null(m.CalculatedDiff);
    }
    [Fact]
    public void PhoneReceipt()
    {
        var rows=Rows(["000 \"ДМОНИС - 2\""], ["ЖАССОВИИ ЧЕК ПРИХОД"], ["4EK: 102.110.65"], ["HAC", "ЦЕНA", "СТОИМОСТЬ"],
            ["МОГУРТ ПИТЬЕООМ ИРБИТСКИЙ", "HAC10", "1.000T. X", "94.99", "94.99"], ["(+) 0510"],
            ["МИНИ КРУАССАНЫ  КРЕМОМ ВА НАСТОВ", "1.000UT. X", "159.99", "159.99"],
            ["БАТОН МОЛОЧНЫЙ НАРЕЗКА П/П НАС10В", "1.000NT. X", "74.99", "74.99"],
            ["МАКАРОННЕ ИЗДЕНИЯ МАКОЯ В НАС10В", "1.000T. X", "69.99", "69.99"],
            ["ЯЦО КУРИНОЕ СТ/СО УПАК. 1 НДС10В", "1.000UT. X 139.99", "139.99"],
            ["ИТОГ:", "..539.95"], ["ВАПИЧАЯ НАЛОГИ: СУММА НДС 10В..", "...49.09"], ["ОПЛАТА: БЕЗНАЛИЧНЫМИ...*.", "..539.95"]);
        Assert.Equal(ReceiptType.Products,ReceiptClassifier.Classify(rows)); Assert.Equal(539.95,Total(rows));
        var items=Items(rows); Assert.Equal(5,items.Count); Assert.All(items,i=>Assert.Equal(1d,i.Quantity));
        Assert.Equal(new[]{94.99,159.99,74.99,69.99,139.99},items.Select(i=>i.Price));
        Assert.Equal(539.95m,items.Sum(i=>D(i.Quantity)*D(i.Price)));
        Assert.DoesNotContain(items,i=>i.Name=="Чек"); Assert.DoesNotContain(items,i=>i.Price==49.09);
    }
    [Fact]
    public void PartialHeaders()
    {
        foreach(var header in new[]{"HAC ЦЕНA СТОИМОСТЬ","ЦЕНА СТОИМОСТЬ","ЦЕНА КОЛ-ВО","ЦЕНА КОЛИЧЕСТВО"}) Assert.True(TotalMarkerRecovery.IsProductZoneHeader(header));
    }
    [Fact]
    public void ExistingHeaders()
    {
        foreach(var header in new[]{"НАИМЕНОВАНИЕ","ЦЕНА ДО СКИДКИ","КОЛИЧ."}) Assert.True(TotalMarkerRecovery.IsProductZoneHeader(header));
    }
    [Fact]
    public void FalseHeaders()
    {
        foreach(var header in new[]{"ЦЕНА","СТОИМОСТЬ","ЦЕНА 34.00 СТОИМОСТЬ 34.00","ЦЕНА И СТОИМОСТЬ ДОСТАВКИ","ОПЛАТА: СТОИМОСТЬ ЦЕНА","СУММА НДС 49.09"}) Assert.False(TotalMarkerRecovery.IsProductZoneHeader(header));
    }
    [Fact]
    public void TypeWithoutTotalMarker() => Assert.Equal(ReceiptType.Products,ReceiptClassifier.Classify(Rows(new string[]{"HAC","ЦЕНA","СТОИМОСТЬ"})));
}
