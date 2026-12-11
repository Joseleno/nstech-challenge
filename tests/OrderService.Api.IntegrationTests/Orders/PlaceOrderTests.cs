using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Orders;

[Collection(ApiCollectionDefinition.Name)]
public sealed class PlaceOrderTests(ApiFactory factory)
{
    private const string AnyId = "01970000-0000-7000-8000-00000000abcd";

    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task Post_WithValidOrder_ReturnsCreatedOrder()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m);
        var mouse = await factory.CreateProductAsync(price: 129.90m);
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (keyboard.Id, 2), (mouse.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var order = await ReadOrderAsync(response);
        response.Headers.Location.ShouldNotBeNull().AbsolutePath.ShouldBe($"/orders/{order.Id}");
        order.CustomerId.ShouldBe(_customerId);
        order.Status.ShouldBe(OrderStatus.Placed);
        order.Currency.ShouldBe("BRL");
        order.Total.ShouldBe(829.70m);
        order.Items
            .Select(item => (item.ProductId, item.UnitPrice, item.Quantity))
            .ShouldBe([(keyboard.Id, 349.90m, 2), (mouse.Id, 129.90m, 1)], ignoreOrder: true);
    }

    [Fact]
    public async Task Post_WithValidOrder_WritesStatusAsTextAmountsWithTwoDecimalsAndDateInUtc()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m);
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (keyboard.Id, 2)));

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var order = json.RootElement;
        order.GetProperty("status").GetString().ShouldBe("Placed");
        order.GetProperty("total").GetRawText().ShouldBe("699.80");
        order.GetProperty("items")[0].GetProperty("lineTotal").GetRawText().ShouldBe("699.80");
        order.GetProperty("createdAt").GetString().ShouldNotBeNull().ShouldEndWith("+00:00");
    }

    [Fact]
    public async Task Post_ThenGetTheLocation_ReturnsTheSameOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var created = await PostAsync(client, OrderFor(_customerId, (keyboard.Id, 1)));

        using var read = await client.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await read.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldBe(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Post_ForAnotherCustomer_ReturnsForbidden()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(Guid.CreateVersion7(), (keyboard.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReadProblemAsync(response)).Code().ShouldBe("Auth.Forbidden");
    }

    [Fact]
    public async Task Post_AsAdminForAnyCustomer_ReturnsCreated()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await PostAsync(client, OrderFor(_customerId, (keyboard.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ReadOrderAsync(response)).CustomerId.ShouldBe(_customerId);
    }

    [Fact]
    public async Task Post_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (Guid.CreateVersion7(), 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData($$"""{"currency":"BRL","items":[{"productId":"{{AnyId}}","quantity":1}]}""", "CustomerId")]
    [InlineData($$"""{"customerId":"00000000-0000-0000-0000-000000000000","currency":"BRL","items":[{"productId":"{{AnyId}}","quantity":1}]}""", "CustomerId")]
    [InlineData($$"""{"customerId":"{{AnyId}}","items":[{"productId":"{{AnyId}}","quantity":1}]}""", "Currency")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"brl","items":[{"productId":"{{AnyId}}","quantity":1}]}""", "Currency")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL"}""", "Items")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL","items":[null]}""", "Items")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL","items":[{"quantity":1}]}""", "Items[0].ProductId")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL","items":[{"productId":"00000000-0000-0000-0000-000000000000","quantity":1}]}""", "Items[0].ProductId")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL","items":[{"productId":"{{AnyId}}","quantity":0}]}""", "Items[0].Quantity")]
    [InlineData($$"""{"customerId":"{{AnyId}}","currency":"BRL","items":[{"productId":"{{AnyId}}","quantity":10001}]}""", "Items[0].Quantity")]
    public async Task Post_WithInvalidFormat_ReturnsBadRequestForTheField(string body, string field)
    {
        using var client = CustomerClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/orders", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadValidationProblemAsync(response)).Errors.ShouldContainKey(field);
    }

    [Fact]
    public async Task Post_WithMoreThanOneHundredItems_ReturnsBadRequest()
    {
        using var client = CustomerClient();
        var items = Enumerable.Range(0, 101).Select(_ => (Guid.CreateVersion7(), 1)).ToArray();

        using var response = await PostAsync(client, OrderFor(_customerId, items));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ReadValidationProblemAsync(response)).Errors.ShouldContainKey("Items");
    }

    [Fact]
    public async Task Post_WithEmptyItems_ReturnsEmptyItemsError()
    {
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId));

        await ShouldBeUnprocessableAsync(response, "Order.EmptyItems");
    }

    [Fact]
    public async Task Post_WithUnknownProduct_ReturnsProductNotFoundError()
    {
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (Guid.CreateVersion7(), 1)));

        await ShouldBeUnprocessableAsync(response, "Product.NotFound");
    }

    [Fact]
    public async Task Post_WithProductInAnotherCurrency_ReturnsCurrencyMismatchError()
    {
        var dollarProduct = await factory.CreateProductAsync(currency: "USD");
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (dollarProduct.Id, 1)));

        await ShouldBeUnprocessableAsync(response, "Order.CurrencyMismatch");
    }

    [Fact]
    public async Task Post_WithQuantityAboveStock_ReturnsStockInsufficientError()
    {
        var keyboard = await factory.CreateProductAsync(stock: 3);
        using var client = CustomerClient();

        using var response = await PostAsync(client, OrderFor(_customerId, (keyboard.Id, 4)));

        await ShouldBeUnprocessableAsync(response, "Stock.Insufficient");
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

    private static object OrderFor(Guid customerId, params (Guid ProductId, int Quantity)[] items) =>
        new { customerId, currency = "BRL", items = items.Select(item => new { productId = item.ProductId, quantity = item.Quantity }) };

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, object body) =>
        client.PostAsJsonAsync("/orders", body, TestContext.Current.CancellationToken);

    private static async Task<OrderDto> ReadOrderAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<OrderDto>(ApiJson.Options, TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static async Task<ProblemDetails> ReadProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static async Task<ValidationProblemDetails> ReadValidationProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static async Task ShouldBeUnprocessableAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ReadProblemAsync(response)).Code().ShouldBe(code);
    }
}
