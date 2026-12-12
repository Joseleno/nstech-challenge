using OrderService.Application.Auth;

namespace OrderService.Application.Orders.Commands.CancelOrder;

public sealed record CancelOrderCommand(Requester Requester, Guid OrderId);
