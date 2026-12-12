using OrderService.Domain.Orders;

namespace OrderService.Application.Abstractions;

// Loads the aggregate that applies a rule and adds new orders. Screen reads go through IOrderQueries.
public interface IOrderRepository
{
    Task<Order?> GetWithItemsAsync(Guid id, CancellationToken cancellationToken);

    void Add(Order order);

    // A single conditional UPDATE: false when the order was no longer in the expected status, because another request
    // changed it first. The database decides which of two concurrent requests wins.
    Task<bool> TryChangeStatusAsync(Guid id, OrderStatus from, OrderStatus to, CancellationToken cancellationToken);
}
