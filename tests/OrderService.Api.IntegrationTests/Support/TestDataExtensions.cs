using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Application.Abstractions;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Support;

// Every test creates its own products, with new Ids, and never depends on the demo data.
internal static class TestDataExtensions
{
    public static async Task<Product> CreateProductAsync(
        this ApiFactory factory, decimal price = 10m, int stock = 10, string currency = "BRL", string name = "Test product")
    {
        var product = Product.Create(Guid.CreateVersion7(), name, new Money(price, Currency.From(currency)), stock);

        await factory.WithDbContextAsync(db =>
        {
            db.Products.Add(product);
            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return product;
    }

    // Saved the way a command saves it: through the repository, inside the transaction runner.
    public static async Task<Order> CreateOrderAsync(
        this ApiFactory factory, IReadOnlyCollection<Product> products, int quantity = 1, Guid? customerId = null, DateTimeOffset? createdAt = null)
    {
        var order = Order.Place(
            Guid.CreateVersion7(),
            customerId ?? Guid.CreateVersion7(),
            products.First().UnitPrice.Currency,
            [.. products.Select(product => new RequestedItem(product.Id, quantity))],
            products,
            createdAt ?? DateTimeOffset.UtcNow).Value;

        await factory.WithScopeAsync(services =>
            services.GetRequiredService<ITransactionRunner>().ExecuteAsync(
                _ =>
                {
                    services.GetRequiredService<IOrderRepository>().Add(order);
                    return Task.FromResult(Result.Success(order));
                },
                TestContext.Current.CancellationToken));

        return order;
    }

    public static Task<int> CountOrdersAsync(this ApiFactory factory, Guid customerId) =>
        factory.WithDbContextAsync(db => db.Orders.CountAsync(order => order.CustomerId == customerId, TestContext.Current.CancellationToken));

    public static Task<OrderStatus> ReadStatusAsync(this ApiFactory factory, Order order) =>
        factory.WithDbContextAsync(db => db.Orders
            .Where(o => o.Id == order.Id)
            .Select(o => o.Status)
            .SingleAsync(TestContext.Current.CancellationToken));

    public static Task<int> ReadStockAsync(this ApiFactory factory, Product product) =>
        factory.WithDbContextAsync(db => db.Products
            .Where(p => p.Id == product.Id)
            .Select(p => p.AvailableQuantity)
            .SingleAsync(TestContext.Current.CancellationToken));

    // Stands for other orders taking the stock between the creation of an order and its confirmation.
    public static Task<int> SetStockAsync(this ApiFactory factory, Product product, int stock) =>
        factory.WithDbContextAsync(db => db.Products
            .Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.AvailableQuantity, stock), TestContext.Current.CancellationToken));
}
