using System.Net;
using System.Text;
using System.Text.Json;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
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

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2), (mouse.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var order = await response.ReadOrderAsync();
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

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)));

        using var json = JsonDocument.Parse(await response.ReadBodyAsync());
        var order = json.RootElement;
        order.GetProperty("status").GetString().ShouldBe("Placed");
        order.GetProperty("total").GetRawText().ShouldBe("699.80");
        order.GetProperty("items")[0].GetProperty("lineTotal").GetRawText().ShouldBe("699.80");
        order.GetProperty("createdAt").GetString().ShouldNotBeNull().ShouldEndWith("+00:00");
    }

    // The stock is checked on creation but only taken on confirmation, so a placed order holds none of it.
    [Fact]
    public async Task Post_WithValidOrder_LeavesTheStockUntouched()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Post_ThenGetTheLocation_ReturnsTheSameOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var created = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)));

        using var read = await client.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await read.ReadBodyAsync()).ShouldBe(await created.ReadBodyAsync());
    }

    [Fact]
    public async Task Post_ForAnotherCustomer_ReturnsForbidden()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(Guid.CreateVersion7(), (keyboard.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.ReadProblemAsync()).Code().ShouldBe("Auth.Forbidden");
    }

    [Fact]
    public async Task Post_AsAdminForAnyCustomer_ReturnsCreated()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await response.ReadOrderAsync()).CustomerId.ShouldBe(_customerId);
    }

    [Fact]
    public async Task Post_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (Guid.CreateVersion7(), 1)));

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
        (await response.ReadValidationProblemAsync()).Errors.ShouldContainKey(field);
    }

    [Fact]
    public async Task Post_WithMoreThanOneHundredItems_ReturnsBadRequest()
    {
        using var client = CustomerClient();
        var items = Enumerable.Range(0, 101).Select(_ => (Guid.CreateVersion7(), 1)).ToArray();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, items));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.ShouldContainKey("Items");
    }

    // There is no implicit required rule on the request: the body binder is what keeps a null one out of the action.
    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task Post_WithEmptyOrNullBody_ReturnsBadRequest(string body)
    {
        using var client = CustomerClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/orders", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Post_WithQuantityAsText_ReturnsBadRequestForTheField()
    {
        using var client = CustomerClient();
        using var content = new StringContent(
            $$"""{"customerId":"{{_customerId}}","currency":"BRL","items":[{"productId":"{{AnyId}}","quantity":"2"}]}""",
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync("/orders", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.ShouldContainKey("$.items[0].quantity");
    }

    // The parser's own message names the request type and the byte position; the client gets a fixed text,
    // and only for the field: the body was there, so there is no error saying the request is missing.
    [Fact]
    public async Task Post_WithValueThatIsNotJsonOfTheFieldType_ReturnsBadRequestOnlyForTheFieldWithoutParserDetails()
    {
        using var client = CustomerClient();
        using var content = new StringContent("""{"customerId":"not-a-guid","currency":"BRL","items":[]}""", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/orders", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var error = (await response.ReadValidationProblemAsync()).Errors.ShouldHaveSingleItem();
        error.Key.ShouldBe("$.customerId");
        error.Value.ShouldBe(["The input was not valid."]);
    }

    [Fact]
    public async Task Post_WithEmptyItems_ReturnsEmptyItemsError()
    {
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId));

        await ShouldBeUnprocessableAsync(response, "Order.EmptyItems");
    }

    [Fact]
    public async Task Post_WithUnknownProduct_ReturnsProductNotFoundError()
    {
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (Guid.CreateVersion7(), 1)));

        await ShouldBeUnprocessableAsync(response, "Product.NotFound");
    }

    [Fact]
    public async Task Post_WithProductInAnotherCurrency_ReturnsCurrencyMismatchError()
    {
        var dollarProduct = await factory.CreateProductAsync(currency: "USD");
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (dollarProduct.Id, 1)));

        await ShouldBeUnprocessableAsync(response, "Order.CurrencyMismatch");
    }

    [Fact]
    public async Task Post_WithQuantityAboveStock_ReturnsStockInsufficientError()
    {
        var keyboard = await factory.CreateProductAsync(stock: 3);
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 4)));

        await ShouldBeUnprocessableAsync(response, "Stock.Insufficient");
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

    private static object OrderFor(Guid customerId, params (Guid ProductId, int Quantity)[] items) =>
        new { customerId, currency = "BRL", items = items.Select(item => new { productId = item.ProductId, quantity = item.Quantity }) };



    private static async Task ShouldBeUnprocessableAsync(HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadProblemAsync()).Code().ShouldBe(code);
    }
}
