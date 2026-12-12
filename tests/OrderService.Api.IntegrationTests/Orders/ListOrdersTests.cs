using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;
using OrderService.Application.Orders.Queries.ListOrders;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Orders;

// Orders from other tests stay in the shared database, so each test filters by its own customer or by a time window of its own.
[Collection(ApiCollectionDefinition.Name)]
public sealed class ListOrdersTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _customerId = Guid.CreateVersion7();

    [Fact]
    public async Task List_AsCustomerWithoutFilter_ReturnsOnlyOwnOrders()
    {
        var first = await CreateOrderAsync(_customerId);
        var second = await CreateOrderAsync(_customerId);
        await CreateOrderAsync(Guid.CreateVersion7());
        using var client = CustomerClient();

        var page = await ListAsync(client, "");

        page.Items.Select(order => order.Id).ShouldBe([first.Id, second.Id], ignoreOrder: true);
        page.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task List_AsCustomerFilteringByAnotherCustomer_ReturnsForbidden()
    {
        using var client = CustomerClient();

        using var response = await client.GetAsync($"/orders?customerId={Guid.CreateVersion7()}", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.ReadProblemAsync()).Code().ShouldBe("Auth.Forbidden");
    }

    [Fact]
    public async Task List_AsCustomerFilteringByThemselves_ReturnsOwnOrders()
    {
        var order = await CreateOrderAsync(_customerId);
        using var client = CustomerClient();

        var page = await ListAsync(client, $"customerId={_customerId}");

        page.Items.ShouldHaveSingleItem().Id.ShouldBe(order.Id);
    }

    [Fact]
    public async Task List_AsAdminWithoutCustomer_ReturnsOrdersOfEveryCustomer()
    {
        var window = UniqueWindow();
        var mine = await CreateOrderAsync(_customerId, window);
        var someoneElses = await CreateOrderAsync(Guid.CreateVersion7(), window.AddSeconds(1));
        using var admin = factory.CreateAuthenticatedClient(Roles.Admin);

        var page = await ListAsync(admin, $"from={Encode(window)}&to={Encode(window.AddMinutes(1))}");

        page.Items.Select(order => order.Id).ShouldBe([someoneElses.Id, mine.Id]);
    }

    [Fact]
    public async Task List_AsAdminFilteringByCustomer_ReturnsThatCustomersOrders()
    {
        var order = await CreateOrderAsync(_customerId);
        await CreateOrderAsync(Guid.CreateVersion7());
        using var admin = factory.CreateAuthenticatedClient(Roles.Admin);

        var page = await ListAsync(admin, $"customerId={_customerId}");

        page.Items.ShouldHaveSingleItem().Id.ShouldBe(order.Id);
    }

    [Fact]
    public async Task List_WithPage_ReturnsThatPageNewestFirstAndTheTotalCount()
    {
        var orders = new List<Order>();
        for (var minute = 0; minute < 5; minute++)
        {
            orders.Add(await CreateOrderAsync(_customerId, Start.AddMinutes(minute)));
        }

        using var client = CustomerClient();

        var page = await ListAsync(client, "page=2&pageSize=2");

        page.Items.Select(order => order.Id).ShouldBe([orders[2].Id, orders[1].Id]);
        page.Page.ShouldBe(2);
        page.PageSize.ShouldBe(2);
        page.TotalCount.ShouldBe(5);
    }

    [Fact]
    public async Task List_WithoutPage_ReturnsTheFirstTwentyOrders()
    {
        for (var minute = 0; minute < 21; minute++)
        {
            await CreateOrderAsync(_customerId, Start.AddMinutes(minute));
        }

        using var client = CustomerClient();

        var page = await ListAsync(client, "");

        page.Items.Count.ShouldBe(20);
        page.Page.ShouldBe(1);
        page.PageSize.ShouldBe(20);
        page.TotalCount.ShouldBe(21);
    }

    [Fact]
    public async Task List_OrdersCreatedAtTheSameInstant_AreOrderedByIdDescending()
    {
        var first = await CreateOrderAsync(_customerId, Start);
        var second = await CreateOrderAsync(_customerId, Start);
        using var client = CustomerClient();

        var page = await ListAsync(client, "");

        page.Items.Select(order => order.Id).ShouldBe(new[] { first.Id, second.Id }.OrderByDescending(id => id.ToString()));
    }

    [Fact]
    public async Task List_ByStatus_ReturnsOnlyOrdersInThatStatus()
    {
        var confirmed = await CreateOrderAsync(_customerId);
        await CreateOrderAsync(_customerId);
        using var client = CustomerClient();
        using var confirmation = await client.ConfirmOrderAsync(confirmed.Id);

        var page = await ListAsync(client, "status=Confirmed");

        confirmation.StatusCode.ShouldBe(HttpStatusCode.OK);
        var order = page.Items.ShouldHaveSingleItem();
        order.Id.ShouldBe(confirmed.Id);
        order.Status.ShouldBe(OrderStatus.Confirmed);
        page.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task List_ByDateRange_IncludesFromAndExcludesTo()
    {
        var atStart = await CreateOrderAsync(_customerId, Start);
        var inside = await CreateOrderAsync(_customerId, Start.AddMinutes(1));
        await CreateOrderAsync(_customerId, Start.AddMinutes(2));
        using var client = CustomerClient();

        var page = await ListAsync(client, $"from={Encode(Start)}&to={Encode(Start.AddMinutes(2))}");

        page.Items.Select(order => order.Id).ShouldBe([inside.Id, atStart.Id]);
        page.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task List_FromOnly_ReturnsOrdersFromThatInstantOn()
    {
        await CreateOrderAsync(_customerId, Start);
        var inside = await CreateOrderAsync(_customerId, Start.AddMinutes(1));
        using var client = CustomerClient();

        var page = await ListAsync(client, $"from={Encode(Start.AddMinutes(1))}");

        page.Items.ShouldHaveSingleItem().Id.ShouldBe(inside.Id);
    }

    [Fact]
    public async Task List_ToOnly_ReturnsOrdersBeforeThatInstant()
    {
        var before = await CreateOrderAsync(_customerId, Start);
        await CreateOrderAsync(_customerId, Start.AddMinutes(1));
        using var client = CustomerClient();

        var page = await ListAsync(client, $"to={Encode(Start.AddMinutes(1))}");

        page.Items.ShouldHaveSingleItem().Id.ShouldBe(before.Id);
    }

    [Fact]
    public async Task List_WithDatesInAnotherOffset_FiltersByTheSameInstant()
    {
        await CreateOrderAsync(_customerId, Start);
        var inside = await CreateOrderAsync(_customerId, Start.AddMinutes(1));
        var brasilia = TimeSpan.FromHours(-3);
        using var client = CustomerClient();

        var page = await ListAsync(client, $"from={Encode(Start.AddMinutes(1).ToOffset(brasilia))}&to={Encode(Start.AddMinutes(2).ToOffset(brasilia))}");

        page.Items.ShouldHaveSingleItem().Id.ShouldBe(inside.Id);
    }

    [Fact]
    public async Task List_Always_ReturnsSummariesWithoutItems()
    {
        await CreateOrderAsync(_customerId);
        using var client = CustomerClient();

        using var response = await client.GetAsync("/orders", TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(await response.ReadBodyAsync());
        var order = json.RootElement.GetProperty("items")[0];
        order.GetProperty("status").GetString().ShouldBe("Placed");
        order.GetProperty("currency").GetString().ShouldBe("BRL");
        order.GetProperty("total").GetRawText().ShouldBe("10.00");
        order.TryGetProperty("items", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("page=0", "Page")]
    [InlineData("page=21474837", "Page")]
    [InlineData("pageSize=0", "PageSize")]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("status=Shipped", "Status")]
    [InlineData("status=9", "Status")]
    [InlineData("status=1", "Status")]
    [InlineData("status=Placed,Confirmed", "Status")]
    [InlineData("from=2026-12-01T00:00:00", "From")]
    [InlineData("to=2026-12-01", "To")]
    [InlineData("from=12/01/2026", "From")]
    [InlineData("customerId=00000000-0000-0000-0000-000000000000", "CustomerId")]
    [InlineData("from=yesterday", "From")]
    [InlineData("from=2026-12-02T00:00:00Z&to=2026-12-01T00:00:00Z", "From")]
    public async Task List_WithInvalidQuery_ReturnsBadRequestForTheField(string query, string field)
    {
        using var client = CustomerClient();

        using var response = await client.GetAsync($"/orders?{query}", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.ReadValidationProblemAsync()).Errors.ShouldContainKey(field);
    }

    [Fact]
    public async Task List_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/orders", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private HttpClient CustomerClient() => factory.CreateAuthenticatedClient(Roles.Customer, _customerId);

    private async Task<Order> CreateOrderAsync(Guid customerId, DateTimeOffset? createdAt = null) =>
        await factory.CreateOrderAsync([await factory.CreateProductAsync()], customerId: customerId, createdAt: createdAt);

    private static async Task<OrderPage> ListAsync(HttpClient client, string query)
    {
        using var response = await client.GetAsync($"/orders?{query}", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<OrderPage>(ApiJson.Options, TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    // A minute far from the dates of every other test, for listings that cannot filter by customer.
    private static DateTimeOffset UniqueWindow() =>
        new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(Random.Shared.Next(0, 50_000_000));

    private static string Encode(DateTimeOffset value) =>
        Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));
}
