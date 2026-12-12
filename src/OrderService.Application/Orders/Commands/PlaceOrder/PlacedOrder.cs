using OrderService.Application.Orders.Queries.GetOrderById;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

// Replayed: an earlier request with the same Idempotency-Key created this order.
public sealed record PlacedOrder(OrderDto Order, bool Replayed);
