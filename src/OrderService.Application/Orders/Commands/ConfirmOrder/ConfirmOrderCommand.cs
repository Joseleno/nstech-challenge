using OrderService.Application.Auth;

namespace OrderService.Application.Orders.Commands.ConfirmOrder;

public sealed record ConfirmOrderCommand(Requester Requester, Guid OrderId);
