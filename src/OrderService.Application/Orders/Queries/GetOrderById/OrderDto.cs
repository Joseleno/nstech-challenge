using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Queries.GetOrderById;

public sealed record OrderDto(
    Guid Id,
    Guid CustomerId,
    OrderStatus Status,
    string Currency,
    decimal Total,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items);
