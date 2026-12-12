using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class OrderPersistenceTests(ApiFactory factory)
{
    [Fact]
    public async Task Add_WithNewOrder_PersistsOrderAndItems()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m, currency: "USD");
        var mouse = await factory.CreateProductAsync(price: 129.90m, currency: "USD");

        var order = await factory.CreateOrderAsync([keyboard, mouse], quantity: 2);

        var loaded = await factory.WithScopeAsync(services =>
            services.GetRequiredService<IOrderRepository>().GetWithItemsAsync(order.Id, TestContext.Current.CancellationToken));
        loaded.ShouldNotBeNull();
        loaded.CustomerId.ShouldBe(order.CustomerId);
        loaded.Status.ShouldBe(OrderStatus.Placed);
        loaded.Total.Amount.ShouldBe(959.60m);
        loaded.Currency.Code.ShouldBe("USD");
        loaded.CreatedAt.ShouldBe(order.CreatedAt);
        loaded.Items
            .Select(item => (item.ProductId, item.UnitPrice, item.Quantity))
            .ShouldBe(new[] { (keyboard.Id, 349.90m, 2), (mouse.Id, 129.90m, 2) }, ignoreOrder: true);
    }

    [Fact]
    public async Task GetWithItemsAsync_WithUnknownId_ReturnsNull()
    {
        var loaded = await factory.WithScopeAsync(services =>
            services.GetRequiredService<IOrderRepository>().GetWithItemsAsync(Guid.CreateVersion7(), TestContext.Current.CancellationToken));

        loaded.ShouldBeNull();
    }

    // A status is written only by a conditional UPDATE; a tracked order would also be saved, without condition, by SaveChanges.
    [Fact]
    public async Task GetWithItemsAsync_WhenTheLoadedOrderChanges_DoesNotSaveTheChange()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        await factory.WithScopeAsync(async services =>
        {
            var loaded = await services.GetRequiredService<IOrderRepository>().GetWithItemsAsync(order.Id, TestContext.Current.CancellationToken);
            loaded!.Confirm();
            return await services.GetRequiredService<ITransactionRunner>()
                .ExecuteAsync(_ => Task.FromResult(Result.Success(true)), TestContext.Current.CancellationToken);
        });

        (await ReadStatusAsync(order.Id)).ShouldBe(OrderStatus.Placed);
    }

    [Fact]
    public async Task TryChangeStatusAsync_FromCurrentStatus_ChangesStatus()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var changed = await TryChangeStatusAsync(order.Id, OrderStatus.Placed, OrderStatus.Confirmed);

        changed.ShouldBeTrue();
        (await ReadStatusAsync(order.Id)).ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task TryChangeStatusAsync_FromAnotherStatus_ReturnsFalseAndKeepsStatus()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var changed = await TryChangeStatusAsync(order.Id, OrderStatus.Confirmed, OrderStatus.Canceled);

        changed.ShouldBeFalse();
        (await ReadStatusAsync(order.Id)).ShouldBe(OrderStatus.Placed);
    }

    public static TheoryData<OrderStatus> AllStatuses => new(Enum.GetValues<OrderStatus>());

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public async Task Update_WithEveryStatusOfTheEnum_IsAcceptedByDatabase(OrderStatus status)
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var rows = await factory.WithDbContextAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE orders SET status = {status.ToString()} WHERE id = {order.Id}", TestContext.Current.CancellationToken));

        rows.ShouldBe(1);
    }

    [Fact]
    public async Task Update_WithUnknownStatus_IsRejectedByDatabase()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var exception = await Should.ThrowAsync<PostgresException>(() => factory.WithDbContextAsync(db =>
            db.Database.ExecuteSqlAsync($"UPDATE orders SET status = 'Shipped' WHERE id = {order.Id}", TestContext.Current.CancellationToken)));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Insert_ItemWithZeroQuantity_IsRejectedByDatabase()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);
        var otherProduct = await factory.CreateProductAsync();

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertItemAsync(order.Id, otherProduct.Id, quantity: 0));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task Insert_ItemForUnknownProduct_IsRejectedByDatabase()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        var exception = await Should.ThrowAsync<PostgresException>(() => InsertItemAsync(order.Id, Guid.CreateVersion7(), quantity: 1));

        exception.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact]
    public async Task Delete_Order_DeletesItsItems()
    {
        var order = await factory.CreateOrderAsync([await factory.CreateProductAsync()]);

        await factory.WithDbContextAsync(db =>
            db.Database.ExecuteSqlAsync($"DELETE FROM orders WHERE id = {order.Id}", TestContext.Current.CancellationToken));

        var remainingItems = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM order_items WHERE order_id = {order.Id}")
            .SingleAsync(TestContext.Current.CancellationToken));
        remainingItems.ShouldBe(0);
    }

    [Fact]
    public async Task Migration_ForOrders_CreatesListingIndexesInPaginationOrder()
    {
        var definitions = await factory.WithDbContextAsync(db => db.Database
            .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE tablename = 'orders' AND indexname LIKE 'ix_%'")
            .ToListAsync(TestContext.Current.CancellationToken));

        definitions.ShouldBe(
            [
                "CREATE INDEX ix_orders_created_at_id ON public.orders USING btree (created_at DESC, id DESC)",
                "CREATE INDEX ix_orders_customer_id_created_at_id ON public.orders USING btree (customer_id, created_at DESC, id DESC)",
            ],
            ignoreOrder: true);
    }

    private Task<bool> TryChangeStatusAsync(Guid orderId, OrderStatus from, OrderStatus to) =>
        factory.WithScopeAsync(services =>
            services.GetRequiredService<IOrderRepository>().TryChangeStatusAsync(orderId, from, to, TestContext.Current.CancellationToken));

    private Task<OrderStatus> ReadStatusAsync(Guid orderId) =>
        factory.WithDbContextAsync(db => db.Orders
            .Where(order => order.Id == orderId)
            .Select(order => order.Status)
            .SingleAsync(TestContext.Current.CancellationToken));

    private Task<int> InsertItemAsync(Guid orderId, Guid productId, int quantity) =>
        factory.WithDbContextAsync(db => db.Database.ExecuteSqlAsync(
            $"INSERT INTO order_items (order_id, product_id, unit_price, quantity) VALUES ({orderId}, {productId}, 10, {quantity})",
            TestContext.Current.CancellationToken));
}
