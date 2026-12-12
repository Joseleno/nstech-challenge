using System.Net;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Orders;

[Collection(ApiCollectionDefinition.Name)]
public sealed class CancelOrderTests(ApiFactory factory)
{
    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task Cancel_PlacedOrder_ReturnsCanceledOrderAndKeepsStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await client.CancelOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_ConfirmedOrder_GivesStockBack()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var confirmed = await client.ConfirmOrderAsync(order.Id);

        using var response = await client.CancelOrderAsync(order.Id);

        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_CanceledOrder_ReturnsTheSameOrderWithoutGivingStockBackAgain()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var confirmed = await client.ConfirmOrderAsync(order.Id);
        using var first = await client.CancelOrderAsync(order.Id);

        using var second = await client.CancelOrderAsync(order.Id);

        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await second.ReadBodyAsync()).ShouldBe(await first.ReadBodyAsync());
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_OrderOfAnotherCustomer_ReturnsNotFoundAndLeavesTheOrderConfirmed()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: Guid.CreateVersion7());
        using var admin = factory.CreateAuthenticatedClient(Roles.Admin);
        using var confirmed = await admin.ConfirmOrderAsync(order.Id);
        using var client = CustomerClient();

        using var response = await client.CancelOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
        (await factory.ReadStatusAsync(order)).ShouldBe(OrderStatus.Confirmed);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(3);
    }

    [Fact]
    public async Task Cancel_UnknownOrder_ReturnsNotFound()
    {
        using var client = CustomerClient();

        using var response = await client.CancelOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
    }

    [Fact]
    public async Task Cancel_AsAdmin_CancelsOrderOfAnyCustomer()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()], customerId: _customerId);
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await client.CancelOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
    }

    [Fact]
    public async Task Cancel_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.CancelOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);
}
