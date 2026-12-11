using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders.Queries.GetOrderById;

namespace OrderService.Infrastructure.Persistence;

internal sealed class OrderQueries(OrderServiceDbContext dbContext) : IOrderQueries
{
    public Task<OrderDto?> GetByIdAsync(Guid id, Guid? customerId, CancellationToken cancellationToken)
    {
        var orders = dbContext.Orders.AsNoTracking().Where(order => order.Id == id);

        if (customerId is not null)
        {
            orders = orders.Where(order => order.CustomerId == customerId);
        }

        return orders
            .Select(order => new OrderDto(
                order.Id,
                order.CustomerId,
                order.Status,
                order.Total.Currency.Code,
                order.Total.Amount,
                order.CreatedAt,
                order.Items
                    .OrderBy(item => item.ProductId)
                    .Select(item => new OrderItemDto(item.ProductId, item.UnitPrice, item.Quantity))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
