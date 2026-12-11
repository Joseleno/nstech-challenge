using OrderService.Domain.Common;

namespace OrderService.Domain.Products;

public static class StockErrors
{
    public static Error Insufficient(Guid productId) =>
        new("Stock.Insufficient", $"Product '{productId}' does not have enough stock for this order.", ErrorType.Rule);
}
