using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Domain.Orders;

namespace OrderService.Infrastructure.Persistence;

internal sealed class OrderRepository(OrderServiceDbContext dbContext) : IOrderRepository
{
    // Without tracking: a status change is written by a conditional UPDATE, never by the change tracker.
    public Task<Order?> GetWithItemsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Orders.AsNoTracking().SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    public void Add(Order order) => dbContext.Orders.Add(order);
}
