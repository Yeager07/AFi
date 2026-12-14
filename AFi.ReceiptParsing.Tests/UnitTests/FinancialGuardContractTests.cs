using AFi.ReceiptParsing.Models;
using AFi.ReceiptParsing.Parsers;
using AFi.ReceiptParsing.Processing;
using Xunit;

namespace AFi.ReceiptParsing.Tests.UnitTests;

public sealed class FinancialGuardContractTests
{
    private static OcrRow[] Rows(params string[] lines) => lines.Select((line, i) => new OcrRow
    {
        Blocks = [new OcrBlock { Text = line, Confidence = .99,
            BoundingBox = [new(0, i * 30), new(200, i * 30), new(200, i * 30 + 10), new(0, i * 30 + 10)] }]
    }).ToArray();
    private static OcrRow[] Receipt(params string[] lines) => Rows(["КАССОВЫЙ ЧЕК", "ПРИХОД", "НАИМЕНОВАНИЕ", .. lines]);
    private static double? Total(IReadOnlyList<OcrRow> rows) => ReceiptTotalResolver.FindTotal(rows,
        ProductParsingPipeline.ConfirmPriceFirst, InlineTaxProductParser.ConfirmInlineTax).Amount;
    private static void Reject(params string[] lines) => Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Receipt(lines)));
    private static void SingleItem(OcrRow[] rows, double quantity, double price, double total)
    {
        var item = Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows));
        Assert.Equal(quantity, item.Quantity); Assert.Equal(price, item.Price); Assert.Equal(total, item.Total);
    }

    [Fact]
    public void FrozenBurger()
    {
        var rows = Rows("КАССОВЫЙ ЧЕК", "БУРГЕР ЗАМОРОЖЕННЫЙ", "ИТОГ 149.00");
        Assert.Equal(ReceiptType.Products, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void DishwasherTablets()
    {
        var rows = Rows("КАССОВЫЙ ЧЕК", "ТАБЛЕТКИ ДЛЯ ПОСУДОМОЕЧНОЙ МАШИНЫ", "ИТОГ 299.00");
        Assert.Equal(ReceiptType.Products, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void SbpRetail()
    {
        var rows = Rows("КАССОВЫЙ ЧЕК", "ОПЛАТА ЧЕРЕЗ СБП", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Products, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void GiftTicketOnly()
    {
        var rows = Rows("ПОДАРОЧНЫЙ БИЛЕТ НА АВТОБУС");
        Assert.Equal(ReceiptType.Unknown, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void SbpOnly()
    {
        var rows = Rows("СБП");
        Assert.Equal(ReceiptType.Unknown, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void PharmacyWordAfterTableHeader()
    {
        var rows = Rows("КАССОВЫЙ ЧЕК", "НАИМЕНОВАНИЕ", "АПТЕКА ДОМАШНЯЯ", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Products, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void PharmacyHeader()
    {
        var rows = Rows("АПТЕКА ВИТА", "КАССОВЫЙ ЧЕК", "НАИМЕНОВАНИЕ", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Pharmacy, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void IncompleteForm()
    {
        var rows = Rows("БЛАНК-ЗАКАЗ", "НЕ ОПЛАЧЕН", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Form, ReceiptClassifier.Classify(rows));
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
    }

    [Fact]
    public void IncompleteTerminal()
    {
        var rows = Rows("ТЕРМИНАЛ: TEST", "ОПЛАТА", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Terminal, ReceiptClassifier.Classify(rows));
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
    }

    [Fact]
    public void TransferWithoutAmount()
    {
        var rows = Rows("ЧЕК ПО ОПЕРАЦИИ", "ПЕРЕВОД ПО СБП", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Transfer, ReceiptClassifier.Classify(rows));
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
    }

    [Fact]
    public void IncompleteTicket()
    {
        var rows = Rows("БИЛЕТ НА АВТОБУС", "КАССОВЫЙ ЧЕК", "ИТОГ 100.00");
        Assert.Equal(ReceiptType.Tickets, ReceiptClassifier.Classify(rows));
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
    }

    [Fact]
    public void AuxiliaryTotalOnly()
    {
        var rows = Rows("ИТОГ КОМИССИИ 100.00");
        Assert.Equal(ReceiptType.Unknown, ReceiptClassifier.Classify(rows));
    }

    [Fact]
    public void NegativeReceiptTotal()
    {
        foreach (var line in new[] { "ИТОГ -100.00", "ИТОГО К ОПЛАТЕ −100.00" })
        {
            Assert.Null(Total(Receipt(line))); Reject(line);
        }
    }

    [Fact]
    public void SplitNegativeTotal()
    {
        Reject("ИТОГ", "-100.00");
    }

    [Fact]
    public void ConflictingSplitTotals()
    {
        Reject("ИТОГ", "100.00", "ИТОГО 200.00");
    }

    [Fact]
    public void AuxiliaryTotals()
    {
        foreach (var text in new[] { "ИТОГ КОМИССИИ", "ИТОГО СКИДОК", "ИТОГО БОНУСОВ", "ИТОГО БАЛЛОВ", "ИТОГ НДС", "ИТОГ СДАЧА" })
        {
            var rows = Receipt(text + " 10.00");
            Assert.Null(Total(rows)); Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(rows));
        }
    }

    [Fact]
    public void AuxiliaryAfterActualTotal()
    {
        var rows = Receipt("ИТОГ 100.00", "ИТОГО СКИДОК 200.00");
        Assert.Equal(100d, Total(rows));
        Assert.Equal(100d, Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows)).Total);
    }

    [Fact]
    public void ConflictingSplitPayment()
    {
        Reject("ИТОГ 100.00", "БЕЗНАЛИЧНЫМИ", "200.00");
    }

    [Fact]
    public void MixedPayment()
    {
        Assert.Equal(100d, Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(Receipt("ИТОГ 100.00", "НАЛИЧНЫМИ 30.00", "БЕЗНАЛИЧНЫМИ 70.00"))).Total);
        Reject("ИТОГ 100.00", "НАЛИЧНЫМИ 30.00", "БЕЗНАЛИЧНЫМИ 80.00");
    }

    [Fact]
    public void ChangeIsNotPayment()
    {
        Assert.Equal(100d, Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(Receipt("ИТОГ 100.00", "НАЛИЧНЫМИ 100.00", "ПОЛУЧЕНО 500.00", "СДАЧА 400.00"))).Total);
    }

    [Fact]
    public void ZeroTotal()
    {
        Assert.Equal(0d, Total(Receipt("ИТОГ 0.00")));
        Reject("МОЛОКО 1ШТ. X 100.00 100.00", "ИТОГ 0.00");
    }

    [Fact]
    public void Gift()
    {
        SingleItem(Receipt("ПОДАРОК 1ШТ. X 0.00 0.00", "ИТОГ 0.00"), 1, 0, 0);
    }

    [Fact]
    public void FractionalPrice()
    {
        SingleItem(Receipt("ПАРФЮМ 1ШТ. X 0.25 0.25", "ИТОГ 0.25"), 1, .25, .25);
    }

    [Fact]
    public void Weight()
    {
        SingleItem(Receipt("ЯБЛОКИ 0.321КГ X 749.00 240.43", "ИТОГ 240.43"), .321, 749, 240.43);
    }

    [Fact]
    public void CommaAndShortIntegerTotals()
    {
        foreach (var (text, value) in new[] { ("ИТОГ 100,25", 100.25), ("ИТОГ 35", 35d) })
        {
            var rows = Receipt(text); Assert.Equal(value, Total(rows));
            Assert.Equal(value, Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(rows)).Total);
        }
    }

    [Fact]
    public void PriceFirstNegativeQuantity()
    {
        Reject("Капучино 100.00*-1WT. =100.00", "ИТОГ 100.00");
    }

    [Fact]
    public void PriceFirstNegativePrice()
    {
        Reject("Капучино -100.00*1WT. =100.00", "ИТОГ 100.00");
    }

    [Fact]
    public void CancelledTransfer()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("Чек по операции", "Перевод по СБП", "Сумма перевода", "500.00 P", "Комиссия", "0.00 P", "Номер операции в Сбп", "TEST", "ОТМЕНА ОПЕРАЦИИ")));
    }

    [Fact]
    public void DuplicateTransfer()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("Чек по операции", "Перевод по СБП", "Сумма перевода", "500.00 P", "Комиссия", "0.00 P", "Номер операции в Сбп", "TEST", "Сумма перевода", "500.00 P")));
    }

    [Fact]
    public void TicketPayment()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("БИЛЕТ НА АВТОБУС", "ПОЛНЫЙ БИЛЕТ", "СТОИМОСТЬ ПО ТАРИФУ 735", "КАССОВЫЙ ЧЕК/ПРИХОД", "БHЛЕТ 123456 ПАССАЖИРСКИИ", "1X 735.00", "735.00", "НТОГ", "735.00", "ПОЛУЧЕНО: 730.00")));
    }

    [Fact]
    public void TicketQuantity()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("БИЛЕТ НА АВТОБУС", "ПОЛНЫЙ БИЛЕТ", "СТОИМОСТЬ ПО ТАРИФУ 735", "КАССОВЫЙ ЧЕК/ПРИХОД", "БHЛЕТ 123456 ПАССАЖИРСКИИ", "2X 735.00", "735.00", "НТОГ", "735.00", "ПОЛУЧЕНО: 735.00")));
    }

    [Fact]
    public void TicketTariff()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("БИЛЕТ НА АВТОБУС", "ПОЛНЫЙ БИЛЕТ", "СТОИМОСТЬ ПО ТАРИФУ 730", "КАССОВЫЙ ЧЕК/ПРИХОД", "БHЛЕТ 123456 ПАССАЖИРСКИИ", "1X 735.00", "735.00", "НТОГ", "735.00", "ПОЛУЧЕНО: 735.00")));
    }

    [Fact]
    public void TerminalDeclined()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("ТЕPМИНAЛ: TEST", "ОПЛАТА", "НЕ ОДОБРЕНО", "500.00 RUB", "CYMMA:", "КОМИССИЯ БАНКА-ЭКВАЙЕРА: Q.00 RUB")));
    }

    [Fact]
    public void TerminalAmbiguous()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("ТЕPМИНAЛ: TEST", "ОПЛАТА", "ОДОБРЕНО", "500.00 RUB", "CYMMA:", "510.00 RUB", "КОМИССИЯ БАНКА-ЭКВАЙЕРА: Q.00 RUB")));
    }

    [Fact]
    public void TerminalDuplicateLabel()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("ТЕPМИНAЛ: TEST", "ОПЛАТА", "ОДОБРЕНО", "500.00 RUB", "CYMMA:", "КОМИССИЯ БАНКА-ЭКВАЙЕРА: Q.00 RUB", "СУММА: 500.00 RUB")));
    }

    [Fact]
    public void FiscalRefund()
    {
        Assert.Empty(ReceiptParsingPipeline.ParseStructuredItems(Rows("КАССОВЫЙ ЧЕК", "ВОЗВРАТ ПРИХОДА", "ИТОГ 500.00")));
    }

    [Fact]
    public void OrdinaryFallback()
    {
        Assert.Equal("Чек", Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(Rows("КАССОВЫЙ ЧЕК", "ПРИХОД", "ИТОГ 500.00"))).Name);
    }

    [Fact]
    public void ProductNameNotStatus()
    {
        Assert.Equal("Чек", Assert.Single(ReceiptParsingPipeline.ParseStructuredItems(Rows("КАССОВЫЙ ЧЕК", "ПРИХОД", "КНИГА ОТМЕНА", "ИТОГ 500.00"))).Name);
    }
}
