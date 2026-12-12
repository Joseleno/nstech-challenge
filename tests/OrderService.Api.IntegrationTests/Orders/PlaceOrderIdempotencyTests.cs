using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Orders;

[Collection(ApiCollectionDefinition.Name)]
public sealed class PlaceOrderIdempotencyTests(ApiFactory factory)
{
    private readonly Guid _customerId = Guid.CreateVersion7();
    private readonly string _key = Guid.NewGuid().ToString();

    [Fact]
    public async Task Post_SameKeyTwice_ReturnsTheSameOrderMarkedAsReplay()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeTrue();
        first.IsReplay().ShouldBeFalse();
        (await second.ReadOrderAsync()).Id.ShouldBe((await first.ReadOrderAsync()).Id);
        second.Headers.Location.ShouldBe(first.Headers.Location);
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyWithAnotherQuantity_ReturnsKeyReusedError()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await second.ReadProblemAsync()).Code().ShouldBe("Idempotency.KeyReused");
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_SameKeyWithAnotherCurrency_ReturnsKeyReusedError()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await client.PlaceOrderAsync(
            new { customerId = _customerId, currency = "USD", items = new[] { new { productId = keyboard.Id, quantity = 1 } } },
            _key);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await second.ReadProblemAsync()).Code().ShouldBe("Idempotency.KeyReused");
    }

    [Fact]
    public async Task Post_SameKeyFromAdminForAnotherCustomer_ReturnsKeyReusedError()
    {
        var keyboard = await factory.CreateProductAsync();
        var otherCustomerId = Guid.CreateVersion7();
        using var admin = factory.CreateAuthenticatedClient(Roles.Admin);
        using var first = await admin.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await admin.PlaceOrderAsync(OrderFor(otherCustomerId, (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await second.ReadProblemAsync()).Code().ShouldBe("Idempotency.KeyReused");
        (await factory.CountOrdersAsync(otherCustomerId)).ShouldBe(0);
    }

    [Fact]
    public async Task Post_SameKeyWithTheQuantitySplitAcrossLines_ReturnsTheSameOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)), _key);

        using var second = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1), (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeTrue();
        (await second.ReadOrderAsync()).Id.ShouldBe((await first.ReadOrderAsync()).Id);
    }

    [Fact]
    public async Task Post_SameKeyWithItemsInAnotherOrder_ReturnsTheSameOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        var mouse = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1), (mouse.Id, 2)), _key);

        using var second = await client.PlaceOrderAsync(OrderFor(_customerId, (mouse.Id, 2), (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeTrue();
        (await second.ReadOrderAsync()).Id.ShouldBe((await first.ReadOrderAsync()).Id);
    }

    [Fact]
    public async Task Post_SameKeyFromAnotherUser_CreatesAnotherOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        var otherCustomerId = Guid.CreateVersion7();
        using var client = CustomerClient();
        using var otherClient = factory.CreateAuthenticatedClient(Roles.Customer, otherCustomerId);
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await otherClient.PlaceOrderAsync(OrderFor(otherCustomerId, (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeFalse();
        (await second.ReadOrderAsync()).Id.ShouldNotBe((await first.ReadOrderAsync()).Id);
    }

    [Fact]
    public async Task Post_SameKeyFromAdminForTheSameCustomer_CreatesAnotherOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var admin = factory.CreateAuthenticatedClient(Roles.Admin);
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        using var second = await admin.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeFalse();
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(2);
    }

    [Fact]
    public async Task Post_SameKeyAfterAFailedAttempt_CreatesTheOrder()
    {
        var keyboard = await factory.CreateProductAsync(stock: 1);
        using var client = CustomerClient();
        using var failed = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)), _key);
        await factory.SetStockAsync(keyboard, 5);

        using var retried = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 2)), _key);

        failed.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        retried.StatusCode.ShouldBe(HttpStatusCode.Created);
        retried.IsReplay().ShouldBeFalse();
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_ReplayAfterConfirmation_ReturnsTheOrderAsItIsNow()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);
        using var confirmed = await client.ConfirmOrderAsync((await first.ReadOrderAsync()).Id);

        using var replay = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), _key);

        replay.IsReplay().ShouldBeTrue();
        (await replay.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task Post_WithoutKey_CreatesAnOrderEachTime()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();
        using var first = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)));

        using var second = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)));

        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.IsReplay().ShouldBeFalse();
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(2);
    }

    [Fact]
    public async Task Post_WithKeyOfSixtyFourCharacters_CreatesTheOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), new string('k', 64));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Post_WithKeyLongerThanSixtyFourCharacters_ReturnsBadRequest()
    {
        var keyboard = await factory.CreateProductAsync();
        using var client = CustomerClient();

        using var response = await client.PlaceOrderAsync(OrderFor(_customerId, (keyboard.Id, 1)), new string('k', 65));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.ShouldContainKey("Idempotency-Key");
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(0);
    }

    [Fact]
    public async Task Post_WithEmptyKey_ReturnsBadRequest()
    {
        var keyboard = await factory.CreateProductAsync();
        var body = JsonSerializer.SerializeToUtf8Bytes(OrderFor(_customerId, (keyboard.Id, 1)));

        // HttpClient drops a header without a value, so the request is built on the test server itself.
        var context = await factory.Server.SendAsync(
            http =>
            {
                http.Request.Method = HttpMethods.Post;
                http.Request.Path = "/orders";
                http.Request.Headers.Authorization = $"Bearer {TestTokens.Create(_customerId, Roles.Customer)}";
                http.Request.Headers["Idempotency-Key"] = "";
                http.Request.ContentType = "application/json";
                http.Request.Body = new MemoryStream(body);
            },
            TestContext.Current.CancellationToken);

        context.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        (await JsonSerializer.DeserializeAsync<ValidationProblemDetails>(context.Response.Body, ApiJson.Options, TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Errors.ShouldContainKey("Idempotency-Key");
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(0);
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

    private static object OrderFor(Guid customerId, params (Guid ProductId, int Quantity)[] items) =>
        new { customerId, currency = "BRL", items = items.Select(item => new { productId = item.ProductId, quantity = item.Quantity }) };
}
