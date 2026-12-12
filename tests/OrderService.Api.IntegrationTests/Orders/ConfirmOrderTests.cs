using System.Net;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Orders;

[Collection(ApiCollectionDefinition.Name)]
public sealed class ConfirmOrderTests(ApiFactory factory)
{
    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task Confirm_PlacedOrder_ReturnsConfirmedOrderAndTakesStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await client.ConfirmOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Confirmed);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(3);
    }

    [Fact]
    public async Task Confirm_ConfirmedOrder_ReturnsTheSameOrderWithoutTakingStockAgain()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var first = await client.ConfirmOrderAsync(order.Id);

        using var second = await client.ConfirmOrderAsync(order.Id);

        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.ReadBodyAsync()).ShouldBe(await first.ReadBodyAsync());
        (await factory.ReadStockAsync(keyboard)).ShouldBe(3);
    }

    [Fact]
    public async Task Confirm_CanceledOrder_ReturnsInvalidTransitionConflict()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var canceled = await client.CancelOrderAsync(order.Id);

        using var response = await client.ConfirmOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.InvalidTransition");
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    // Stock is taken in ProductId order, and the missing product is the first, the middle or the last one: what was
    // taken before it is rolled back, and what comes after it is never reached.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Confirm_WhenAnItemIsNoLongerInStock_ReturnsConflictForTheProductAndChangesNothing(int missingPosition)
    {
        Product[] products = [await factory.CreateProductAsync(stock: 5), await factory.CreateProductAsync(stock: 5), await factory.CreateProductAsync(stock: 5)];
        var order = await factory.CreateOrderAsync(products, quantity: 2, customerId: _customerId);
        var missing = products.OrderBy(product => product.Id).ElementAt(missingPosition);
        await factory.SetStockAsync(missing, 1);
        using var client = CustomerClient();

        using var response = await client.ConfirmOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.ReadProblemAsync();
        problem.Code().ShouldBe("Stock.NoLongerAvailable");
        problem.Detail.ShouldNotBeNull().ShouldContain(missing.Id.ToString());
        (await Task.WhenAll(products.Select(factory.ReadStockAsync))).ShouldBe(products.Select(product => product == missing ? 1 : 5));
        (await factory.ReadStatusAsync(order)).ShouldBe(OrderStatus.Placed);
    }

    [Fact]
    public async Task Confirm_OrderOfAnotherCustomer_ReturnsNotFoundAndKeepsStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: Guid.CreateVersion7());
        using var client = CustomerClient();

        using var response = await client.ConfirmOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Confirm_UnknownOrder_ReturnsNotFound()
    {
        using var client = CustomerClient();

        using var response = await client.ConfirmOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
    }

    [Fact]
    public async Task Confirm_AsAdmin_ConfirmsOrderOfAnyCustomer()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()], customerId: _customerId);
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await client.ConfirmOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task Confirm_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.ConfirmOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);
}
