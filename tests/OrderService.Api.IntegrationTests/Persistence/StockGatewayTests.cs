using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class StockGatewayTests(ApiFactory factory)
{
    [Fact]
    public async Task TryDecreaseAsync_WithEnoughStock_TakesEveryItem()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var mouse = await factory.CreateProductAsync(stock: 3);
        var order = await factory.CreateOrderAsync([keyboard, mouse], quantity: 3);

        var missingProduct = await TryDecreaseAsync(order.Items);

        missingProduct.ShouldBeNull();
        (await factory.ReadStockAsync(keyboard)).ShouldBe(2);
        (await factory.ReadStockAsync(mouse)).ShouldBe(0);
    }

    [Fact]
    public async Task TryDecreaseAsync_WithoutEnoughStock_ReturnsTheProductAndKeepsItsStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 3);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 3);
        await factory.SetStockAsync(keyboard, 2);

        var missingProduct = await TryDecreaseAsync(order.Items);

        missingProduct.ShouldBe(keyboard.Id);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(2);
    }

    [Fact]
    public async Task IncreaseAsync_ForEveryItem_AddsItsQuantityBackToTheStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var mouse = await factory.CreateProductAsync(stock: 3);
        var order = await factory.CreateOrderAsync([keyboard, mouse], quantity: 2);

        await factory.WithScopeAsync(async services =>
        {
            await services.GetRequiredService<IStockGateway>().IncreaseAsync(order.Items, TestContext.Current.CancellationToken);
            return true;
        });

        (await factory.ReadStockAsync(keyboard)).ShouldBe(7);
        (await factory.ReadStockAsync(mouse)).ShouldBe(5);
    }

    private Task<Guid?> TryDecreaseAsync(IEnumerable<OrderItem> items) =>
        factory.WithScopeAsync(services =>
            services.GetRequiredService<IStockGateway>().TryDecreaseAsync(items, TestContext.Current.CancellationToken));
}
