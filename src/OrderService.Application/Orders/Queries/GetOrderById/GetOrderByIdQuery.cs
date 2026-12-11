using OrderService.Application.Auth;

namespace OrderService.Application.Orders.Queries.GetOrderById;

public sealed record GetOrderByIdQuery(Requester Requester, Guid OrderId);
