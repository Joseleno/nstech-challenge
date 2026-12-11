using OrderService.Domain.Orders;

namespace OrderService.Application.Abstractions;

// Loads the aggregate that applies a rule and adds new orders. Screen reads go through IOrderQueries.
public interface IOrderRepository
{
    Task<Order?> GetWithItemsAsync(Guid id, CancellationToken cancellationToken);

    void Add(Order order);
}
