using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Domain.Orders;

namespace OrderService.Infrastructure.Persistence;

// Items go in ProductId order: two orders with the same products lock their rows in the same order and cannot deadlock.
internal sealed class StockGateway(OrderServiceDbContext dbContext) : IStockGateway
{
    public async Task<Guid?> TryDecreaseAsync(IEnumerable<OrderItem> items, CancellationToken cancellationToken)
    {
        foreach (var item in items.OrderBy(item => item.ProductId))
        {
            var quantity = item.Quantity;

            // The condition is checked again after a concurrent update releases the row, so stock never goes below zero.
            var decreased = await dbContext.Products
                .Where(product => product.Id == item.ProductId && product.AvailableQuantity >= quantity)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(product => product.AvailableQuantity, product => product.AvailableQuantity - quantity),
                    cancellationToken);

            if (decreased == 0)
            {
                return item.ProductId;
            }
        }

        return null;
    }

    public async Task IncreaseAsync(IEnumerable<OrderItem> items, CancellationToken cancellationToken)
    {
        foreach (var item in items.OrderBy(item => item.ProductId))
        {
            var quantity = item.Quantity;

            var increased = await dbContext.Products
                .Where(product => product.Id == item.ProductId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(product => product.AvailableQuantity, product => product.AvailableQuantity + quantity),
                    cancellationToken);

            // The foreign key from order_items keeps the product, so this never happens; if it did, the cancellation
            // would answer 200 without giving the stock back.
            if (increased == 0)
            {
                throw new InvalidOperationException($"Product '{item.ProductId}' was not found while giving its stock back.");
            }
        }
    }
}
