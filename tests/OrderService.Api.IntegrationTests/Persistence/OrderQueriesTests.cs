using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class OrderQueriesTests(ApiFactory factory)
{
    [Fact]
    public async Task GetByIdAsync_ForOwner_ReturnsOrderWithItems()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m, currency: "USD");
        var mouse = await factory.CreateProductAsync(price: 129.90m, currency: "USD");
        var order = await factory.CreateOrderAsync([keyboard, mouse], quantity: 2);

        var dto = await GetByIdAsync(order.Id, order.CustomerId);

        dto.ShouldNotBeNull();
        dto.Id.ShouldBe(order.Id);
        dto.CustomerId.ShouldBe(order.CustomerId);
        dto.Status.ShouldBe(OrderStatus.Placed);
        dto.Currency.ShouldBe("USD");
        dto.Total.ShouldBe(959.60m);
        dto.CreatedAt.ShouldBe(order.CreatedAt);
        dto.Items
            .Select(item => (item.ProductId, item.UnitPrice, item.Quantity, item.LineTotal))
            .ShouldBe([(keyboard.Id, 349.90m, 2, 699.80m), (mouse.Id, 129.90m, 2, 259.80m)], ignoreOrder: true);
    }

    [Fact]
    public async Task GetByIdAsync_WithSeveralItems_ReturnsItemsOrderedByProductId()
    {
        Product[] products = [await factory.CreateProductAsync(), await factory.CreateProductAsync(), await factory.CreateProductAsync()];
        var order = await factory.CreateOrderAsync([.. products.OrderByDescending(product => product.Id)]);

        var dto = await GetByIdAsync(order.Id, order.CustomerId);

        dto.ShouldNotBeNull().Items.Select(item => item.ProductId).ShouldBe(products.Select(product => product.Id).Order());
    }

    // System.Text.Json writes a decimal with its scale: 699.8000 would show up next to a total of 959.60.
    [Fact]
    public async Task GetByIdAsync_ForOwner_ReturnsAmountsWithTwoDecimalPlaces()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2);

        var dto = await GetByIdAsync(order.Id, order.CustomerId);

        dto.ShouldNotBeNull();
        dto.Total.Scale.ShouldBe((byte)2);
        dto.Items.ShouldHaveSingleItem().LineTotal.Scale.ShouldBe((byte)2);
    }

    [Fact]
    public async Task GetByIdAsync_ForAnotherCustomer_ReturnsNull()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var dto = await GetByIdAsync(order.Id, customerId: Guid.CreateVersion7());

        dto.ShouldBeNull();
    }

    [Fact]
    public async Task GetByIdAsync_WithoutCustomer_ReturnsOrder()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var dto = await GetByIdAsync(order.Id, customerId: null);

        dto.ShouldNotBeNull().Id.ShouldBe(order.Id);
    }

    private Task<OrderDto?> GetByIdAsync(Guid id, Guid? customerId) =>
        factory.WithScopeAsync(services =>
            services.GetRequiredService<IOrderQueries>().GetByIdAsync(id, customerId, TestContext.Current.CancellationToken));
}
