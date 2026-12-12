using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Application.Orders.Queries.ListOrders;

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

    public async Task<OrderPage> ListAsync(OrderListFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var orders = dbContext.Orders.AsNoTracking();

        if (filter.CustomerId is { } customerId)
        {
            orders = orders.Where(order => order.CustomerId == customerId);
        }

        if (filter.Status is { } status)
        {
            orders = orders.Where(order => order.Status == status);
        }

        // Npgsql only writes a timestamptz from a DateTimeOffset in UTC; the instant is the same in any offset.
        if (filter.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            orders = orders.Where(order => order.CreatedAt >= fromUtc);
        }

        if (filter.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            orders = orders.Where(order => order.CreatedAt < toUtc);
        }

        var totalCount = await orders.CountAsync(cancellationToken);

        var items = await orders
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new OrderSummaryDto(
                order.Id,
                order.CustomerId,
                order.Status,
                order.Total.Currency.Code,
                order.Total.Amount,
                order.CreatedAt))
            .ToListAsync(cancellationToken);

        return new OrderPage(items, page, pageSize, totalCount);
    }
}
