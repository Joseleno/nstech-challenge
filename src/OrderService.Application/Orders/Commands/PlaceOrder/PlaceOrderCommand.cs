using OrderService.Application.Auth;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

public sealed record PlaceOrderCommand(
    Requester Requester,
    Guid CustomerId,
    Currency Currency,
    IReadOnlyCollection<RequestedItem> Items,
    string? IdempotencyKey);
