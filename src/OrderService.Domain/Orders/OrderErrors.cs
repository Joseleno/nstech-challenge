using OrderService.Domain.Common;

namespace OrderService.Domain.Orders;

public static class OrderErrors
{
    public static readonly Error EmptyItems =
        new("Order.EmptyItems", "An order needs at least one item.", ErrorType.Rule);

    public static readonly Error InvalidQuantity =
        new("Order.InvalidQuantity", "Every item needs a quantity greater than zero.", ErrorType.Rule);

    public static Error CurrencyMismatch(Guid productId) =>
        new("Order.CurrencyMismatch", $"Product '{productId}' is priced in another currency than the order.", ErrorType.Rule);

    public static Error NotFound(Guid orderId) =>
        new("Order.NotFound", $"Order '{orderId}' was not found.", ErrorType.NotFound);

    public static Error InvalidTransition(OrderStatus from, OrderStatus to) =>
        new("Order.InvalidTransition", $"An order in status {from} cannot become {to}.", ErrorType.Conflict);
}
