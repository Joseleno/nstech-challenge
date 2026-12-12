using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Queries.ListOrders;

// Each filter is optional, but a null CustomerId means every customer: only an admin may get it, and ListOrdersHandler
// fills it from Requester.CustomerScope. From is inclusive and To is exclusive, so consecutive ranges never share an order.
public sealed record OrderListFilter(Guid? CustomerId, OrderStatus? Status, DateTimeOffset? From, DateTimeOffset? To);
