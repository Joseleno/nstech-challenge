using OrderService.Domain.Common;

namespace OrderService.Domain.Products;

public static class StockErrors
{
    public static Error Insufficient(Guid productId) =>
        new("Stock.Insufficient", $"Product '{productId}' does not have enough stock for this order.", ErrorType.Rule);

    // A conflict, not a rule: there was stock when the order was placed, and other orders took it before this one was confirmed.
    public static Error NoLongerAvailable(Guid productId) =>
        new("Stock.NoLongerAvailable", $"Product '{productId}' no longer has enough stock to confirm this order.", ErrorType.Conflict);
}
