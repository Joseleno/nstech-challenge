using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Application.Auth;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Concurrency;

// The CI runs every test in this namespace 20 times in a row (a namespace filter in ci.yml): a flaky concurrency test
// is a bug, not bad luck.
[Collection(ApiCollectionDefinition.Name)]
public sealed class OrderConcurrencyTests(ApiFactory factory)
{
    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task Confirm_TenTimesInParallel_TakesStockOnce()
    {
        var keyboard = await factory.CreateProductAsync(stock: 3);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 3, customerId: _customerId);
        using var client = CustomerClient();

        var replies = await InParallelAsync(Times(10, () => client.ConfirmOrderAsync(order.Id)));

        replies.ShouldAllBe(reply => reply.Status == HttpStatusCode.OK && reply.Order.Status == OrderStatus.Confirmed);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(0);
    }

    [Fact]
    public async Task Confirm_TwoOrdersForTheLastUnit_ConfirmsOnlyOne()
    {
        var dock = await factory.CreateProductAsync(stock: 1);
        var first = await factory.CreateOrderAsync([dock], customerId: _customerId);
        var second = await factory.CreateOrderAsync([dock], customerId: _customerId);
        using var client = CustomerClient();

        var replies = await InParallelAsync(() => client.ConfirmOrderAsync(first.Id), () => client.ConfirmOrderAsync(second.Id));

        replies.Select(reply => reply.Status).ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict], ignoreOrder: true);
        replies.Single(reply => reply.Status == HttpStatusCode.Conflict).Code.ShouldBe("Stock.NoLongerAvailable");
        (await factory.ReadStockAsync(dock)).ShouldBe(0);
        (await Task.WhenAll(ReadStatusAsync(client, first.Id), ReadStatusAsync(client, second.Id)))
            .ShouldBe([OrderStatus.Confirmed, OrderStatus.Placed], ignoreOrder: true);
    }

    [Fact]
    public async Task ConfirmAndCancel_AtTheSameTime_EndCanceledWithTheStockBack()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        var replies = await InParallelAsync(() => client.ConfirmOrderAsync(order.Id), () => client.CancelOrderAsync(order.Id));

        // Either order of arrival ends Canceled: a cancellation that comes first makes the confirmation answer 409, and
        // one that comes second finds the order Confirmed and gives the stock back.
        replies[0].Status.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
        if (replies[0].Status == HttpStatusCode.Conflict)
        {
            replies[0].Code.ShouldBe("Order.InvalidTransition");
        }

        replies[1].Status.ShouldBe(HttpStatusCode.OK);
        (await ReadStatusAsync(client, order.Id)).ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_ConfirmedOrderTenTimesInParallel_GivesStockBackOnce()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var confirmed = await client.ConfirmOrderAsync(order.Id);

        var replies = await InParallelAsync(Times(10, () => client.CancelOrderAsync(order.Id)));

        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        replies.ShouldAllBe(reply => reply.Status == HttpStatusCode.OK && reply.Order.Status == OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Confirm_WhenACancellationWinsTheRace_ReturnsInvalidTransition()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => services.GetRequiredService<IOrderRepository>()
                .TryChangeStatusAsync(order.Id, OrderStatus.Placed, OrderStatus.Canceled, ct),
            loser: () => client.ConfirmOrderAsync(order.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.ReadProblemAsync()).Code().ShouldBe("Order.InvalidTransition");
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    // The confirmation found zero rows to update: it reads the order again and answers by what the winner committed.
    [Fact]
    public async Task Confirm_WhenAnotherConfirmationWinsTheRace_ReturnsTheConfirmedOrderAndTakesStockOnce()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => ConfirmInTheWinnerTransactionAsync(services, order, ct),
            loser: () => client.ConfirmOrderAsync(order.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Confirmed);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(3);
    }

    // The confirmation that held the order rolls back, so the waiting one finds it Placed and confirms it as if alone.
    [Fact]
    public async Task Confirm_WhileAConfirmationThatRollsBackHoldsTheOrder_ConfirmsAndTakesStockOnce()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => ConfirmInTheWinnerTransactionAsync(services, order, ct),
            loser: () => client.ConfirmOrderAsync(order.Id),
            winnerCommits: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Confirmed);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(3);
    }

    [Fact]
    public async Task Cancel_WhileAConfirmationThatRollsBackHoldsTheOrder_CancelsWithoutTouchingTheStock()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => ConfirmInTheWinnerTransactionAsync(services, order, ct),
            loser: () => client.CancelOrderAsync(order.Id),
            winnerCommits: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_WhenAConfirmationWinsTheRace_CancelsTheConfirmedOrderAndGivesStockBack()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => ConfirmInTheWinnerTransactionAsync(services, order, ct),
            loser: () => client.CancelOrderAsync(order.Id));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    [Fact]
    public async Task Cancel_WhenAnotherCancellationWinsTheRace_GivesStockBackOnce()
    {
        var keyboard = await factory.CreateProductAsync(stock: 5);
        var order = await factory.CreateOrderAsync([keyboard], quantity: 2, customerId: _customerId);
        using var client = CustomerClient();
        using var confirmed = await client.ConfirmOrderAsync(order.Id);

        using var response = await factory.LoseRaceAsync(
            winner: async (services, ct) =>
            {
                await services.GetRequiredService<IOrderRepository>().TryChangeStatusAsync(order.Id, OrderStatus.Confirmed, OrderStatus.Canceled, ct);
                await services.GetRequiredService<IStockGateway>().IncreaseAsync(order.Items, ct);
            },
            loser: () => client.CancelOrderAsync(order.Id));

        confirmed.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.ReadOrderAsync()).Status.ShouldBe(OrderStatus.Canceled);
        (await factory.ReadStockAsync(keyboard)).ShouldBe(5);
    }

    // Confirmations take the stock while cancellations of confirmed orders give it back, on the same rows at once. Every
    // request goes through the rows in ProductId order, so no two of them wait for each other in a cycle.
    [Fact]
    public async Task ConfirmAndCancel_OrdersSharingTheSameProducts_FinishWithoutDeadlockAndWithMatchingStock()
    {
        using var client = CustomerClient();

        for (var round = 0; round < 10; round++)
        {
            Product[] products = [await factory.CreateProductAsync(stock: 100), await factory.CreateProductAsync(stock: 100), await factory.CreateProductAsync(stock: 100)];
            Order[] orders = [.. await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => factory.CreateOrderAsync(products, customerId: _customerId)))];
            await InParallelAsync(() => client.ConfirmOrderAsync(orders[2].Id), () => client.ConfirmOrderAsync(orders[3].Id));

            var replies = await InParallelAsync(
                () => client.ConfirmOrderAsync(orders[0].Id),
                () => client.ConfirmOrderAsync(orders[1].Id),
                () => client.CancelOrderAsync(orders[2].Id),
                () => client.CancelOrderAsync(orders[3].Id),
                () => client.CancelOrderAsync(orders[0].Id));

            replies.ShouldAllBe(reply => reply.Status == HttpStatusCode.OK || reply.Status == HttpStatusCode.Conflict, $"round {round}");
            var statuses = await Task.WhenAll(orders.Select(factory.ReadStatusAsync));
            var stock = 100 - statuses.Count(status => status == OrderStatus.Confirmed);
            (await Task.WhenAll(products.Select(factory.ReadStockAsync))).ShouldAllBe(left => left == stock, $"round {round}");
        }
    }

    [Fact]
    public async Task Post_TwentyTimesInParallelWithTheSameKey_CreatesOneOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        var key = Guid.NewGuid().ToString();
        using var client = CustomerClient();

        var replies = await InParallelAsync(Times(20, () => client.PlaceOrderAsync(OrderFor(keyboard.Id), key)));

        replies.ShouldAllBe(reply => reply.Status == HttpStatusCode.Created);
        replies.Select(reply => reply.Order.Id).Distinct().ShouldHaveSingleItem();
        replies.Count(reply => !reply.Replayed).ShouldBe(1);
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_WhileAnotherRequestHoldsTheSameKey_WaitsAndAnswersByWhatItCommitted()
    {
        var keyboard = await factory.CreateProductAsync();
        var key = Guid.NewGuid().ToString();
        using var client = CustomerClient();

        // The winner registers the key for another request body, so the loser can only answer KeyReused after waiting.
        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => RegisterKeyAsync(services, key, ct),
            loser: () => client.PlaceOrderAsync(OrderFor(keyboard.Id), key));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadProblemAsync()).Code().ShouldBe("Idempotency.KeyReused");
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(0);
    }

    [Fact]
    public async Task Post_WhileAnotherRequestHoldsTheSameKeyAndRollsBack_CreatesTheOrder()
    {
        var keyboard = await factory.CreateProductAsync();
        var key = Guid.NewGuid().ToString();
        using var client = CustomerClient();

        using var response = await factory.LoseRaceAsync(
            winner: (services, ct) => RegisterKeyAsync(services, key, ct),
            loser: () => client.PlaceOrderAsync(OrderFor(keyboard.Id), key),
            winnerCommits: false);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.IsReplay().ShouldBeFalse();
        (await factory.CountOrdersAsync(_customerId)).ShouldBe(1);
    }

    // What a confirmation writes, in the transaction that wins the race.
    private static async Task ConfirmInTheWinnerTransactionAsync(IServiceProvider services, Order order, CancellationToken cancellationToken)
    {
        await services.GetRequiredService<IOrderRepository>().TryChangeStatusAsync(order.Id, OrderStatus.Placed, OrderStatus.Confirmed, cancellationToken);
        await services.GetRequiredService<IStockGateway>().TryDecreaseAsync(order.Items, cancellationToken);
    }

    // Registers the key with an all-zero hash, which matches no real request.
    private Task<bool> RegisterKeyAsync(IServiceProvider services, string key, CancellationToken cancellationToken) =>
        services.GetRequiredService<IIdempotencyStore>()
            .TryAddAsync(new IdempotencyRecord(_customerId.ToString(), key, RequestHash: new byte[32], Guid.CreateVersion7()), cancellationToken);

    private object OrderFor(Guid productId) =>
        new { customerId = _customerId, currency = "BRL", items = new[] { new { productId, quantity = 1 } } };

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

    private static Func<Task<HttpResponseMessage>>[] Times(int count, Func<Task<HttpResponseMessage>> send) =>
        [.. Enumerable.Repeat(send, count)];

    // Starts every request before awaiting any of them.
    private static Task<Reply[]> InParallelAsync(params Func<Task<HttpResponseMessage>>[] requests) =>
        Task.WhenAll(requests.Select(async send =>
        {
            using var response = await send();
            return new Reply(response.StatusCode, await response.ReadBodyAsync(), response.IsReplay());
        }));

    private static async Task<OrderStatus> ReadStatusAsync(HttpClient client, Guid orderId)
    {
        using var response = await client.GetOrderAsync(orderId);
        return (await response.ReadOrderAsync()).Status;
    }

    private sealed record Reply(HttpStatusCode Status, string Body, bool Replayed)
    {
        public OrderDto Order => JsonSerializer.Deserialize<OrderDto>(Body, ApiJson.Options).ShouldNotBeNull();

        public string? Code => JsonNode.Parse(Body)?["code"]?.GetValue<string>();
    }
}
