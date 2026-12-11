using OrderService.Application.Orders.Queries.GetOrderById;

namespace OrderService.Application.Abstractions;

public interface IOrderQueries
{
    // With a customerId, only that customer's order is found; without one, any order is.
    Task<OrderDto?> GetByIdAsync(Guid id, Guid? customerId, CancellationToken cancellationToken);
}
