using OrderService.Application.Auth;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Queries.ListOrders;

public sealed record ListOrdersQuery(
    Requester Requester,
    Guid? CustomerId,
    OrderStatus? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize);
