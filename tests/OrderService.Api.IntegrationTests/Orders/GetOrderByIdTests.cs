using System.Net;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Orders;

[Collection(ApiCollectionDefinition.Name)]
public sealed class GetOrderByIdTests(ApiFactory factory)
{
    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task Get_OwnOrder_ReturnsOrderWithItems()
    {
        var keyboard = await factory.CreateProductAsync(price: 10m);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 3, customerId: _customerId);
        using var client = factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

        using var response = await client.GetOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var dto = await response.ReadOrderAsync();
        dto.Id.ShouldBe(order.Id);
        dto.CustomerId.ShouldBe(_customerId);
        dto.Status.ShouldBe(OrderStatus.Placed);
        dto.Total.ShouldBe(30m);
        var item = dto.Items.ShouldHaveSingleItem();
        item.ProductId.ShouldBe(keyboard.Id);
        item.Quantity.ShouldBe(3);
    }

    [Fact]
    public async Task Get_OrderOfAnotherCustomer_ReturnsNotFound()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()], customerId: Guid.CreateVersion7());
        using var client = factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

        using var response = await client.GetOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
    }

    [Fact]
    public async Task Get_UnknownOrder_ReturnsNotFound()
    {
        using var client = factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

        using var response = await client.GetOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.NotFound");
    }

    [Fact]
    public async Task Get_AsAdmin_ReturnsOrderOfAnyCustomer()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()], customerId: _customerId);
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await client.GetOrderAsync(order.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var read = await response.ReadOrderAsync();
        read.Id.ShouldBe(order.Id);
        read.CustomerId.ShouldBe(_customerId);
    }

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetOrderAsync(Guid.CreateVersion7());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
