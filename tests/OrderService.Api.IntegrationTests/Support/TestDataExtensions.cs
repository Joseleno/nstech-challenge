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
    public static async Task<Order> CreateOrderAsync(this ApiFactory factory, IReadOnlyCollection<Product> products, int quantity = 1, Guid? customerId = null)
    {
        var order = Order.Place(
            Guid.CreateVersion7(),
            customerId ?? Guid.CreateVersion7(),
            products.First().UnitPrice.Currency,
            [.. products.Select(product => new RequestedItem(product.Id, quantity))],
            products,
            DateTimeOffset.UtcNow).Value;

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
}
