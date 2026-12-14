using AFi.ReceiptParsing.Models;

namespace AFi.ReceiptParsing.Processing;

/// <summary>Аналог Python-функции _financial_items_valid.</summary>
internal static class FinancialItemValidator
{
    internal static bool AreValid(IEnumerable<ReceiptItem> items)
    {
        foreach (var item in items)
        {
            double quantity = item.Quantity;
            double price = item.Price;
            double total = item.Total;

            if (!double.IsFinite(quantity) ||
                !double.IsFinite(price) ||
                !double.IsFinite(total))
                return false;

            if (quantity <= 0 || price < 0 || total < 0 ||
                (price == 0 && total != 0))
                return false;
        }

        return true;
    }
}
