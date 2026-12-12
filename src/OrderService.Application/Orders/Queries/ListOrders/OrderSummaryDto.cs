using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Queries.ListOrders;

// A line of the list: no items, which GET /orders/{id} returns.
public sealed record OrderSummaryDto(
    Guid Id,
    Guid CustomerId,
    OrderStatus Status,
    string Currency,
    decimal Total,
    DateTimeOffset CreatedAt);
