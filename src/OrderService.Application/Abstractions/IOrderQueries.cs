using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Application.Orders.Queries.ListOrders;

namespace OrderService.Application.Abstractions;

public interface IOrderQueries
{
    // With a customerId, only that customer's order is found; without one, any order is.
    Task<OrderDto?> GetByIdAsync(Guid id, Guid? customerId, CancellationToken cancellationToken);

    // Newest first (created_at DESC, id DESC), the order of the listing indexes.
    Task<OrderPage> ListAsync(OrderListFilter filter, int page, int pageSize, CancellationToken cancellationToken);
}
