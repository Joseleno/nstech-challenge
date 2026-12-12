using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Domain.Products;
using OrderService.Infrastructure.Persistence.DemoData;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DatabaseInitializerTests(ApiFactory factory)
{
    [Fact]
    public async Task Startup_WhenMigrationFails_FailsToStart()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();
        await StartAsync(connectionString, seedDemoData: false);
        await ExecuteAsync(connectionString, """DROP TABLE "__EFMigrationsHistory" """);

        // Without the history, the first migration runs again and finds its table already there.
        var exception = await Should.ThrowAsync<PostgresException>(() => StartAsync(connectionString, seedDemoData: false));

        exception.SqlState.ShouldBe(PostgresErrorCodes.DuplicateTable);
    }

    [Fact]
    public async Task Startup_WithDemoDataEnabled_InsertsDemoProductsAsDefined()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();

        await StartAsync(connectionString, seedDemoData: true);

        var rows = await ReadProductsAsync(connectionString);
        rows.ShouldBe(DemoProducts.Create().Select(ProductRow.From), ignoreOrder: true);
    }

    [Fact]
    public async Task Startup_WithDemoDataEnabledTwice_InsertsDemoProductsOnce()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();

        await StartAsync(connectionString, seedDemoData: true);
        await StartAsync(connectionString, seedDemoData: true);

        var rows = await ReadProductsAsync(connectionString);
        rows.Count.ShouldBe(DemoProducts.Create().Count);
    }

    [Fact]
    public async Task Startup_WithDemoDataAfterStockChanged_KeepsChangedStock()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();
        await StartAsync(connectionString, seedDemoData: true);
        await ExecuteAsync(connectionString, "UPDATE products SET available_quantity = 0");

        await StartAsync(connectionString, seedDemoData: true);

        var rows = await ReadProductsAsync(connectionString);
        rows.ShouldAllBe(row => row.AvailableQuantity == 0);
    }

    [Fact]
    public async Task Startup_WithDemoDataOnSeveralInstancesAtOnce_InsertsDemoProductsOnce()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();
        await StartAsync(connectionString, seedDemoData: false);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            Task.Run(() => StartAsync(connectionString, seedDemoData: true), TestContext.Current.CancellationToken)));

        var rows = await ReadProductsAsync(connectionString);
        rows.Count.ShouldBe(DemoProducts.Create().Count);
    }

    [Theory]
    [InlineData("Database:MigrateOnStartup")]
    [InlineData("Database:SeedDemoData")]
    public async Task Startup_WithFlagThatIsNotABoolean_FailsToStart(string key)
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();

        var exception = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(connectionString, (key, "yes")));

        exception.Message.ShouldContain(key);
    }

    private Task StartAsync(string connectionString, bool seedDemoData) =>
        StartAsync(connectionString, ("Database:SeedDemoData", seedDemoData ? "true" : "false"));

    private async Task StartAsync(string connectionString, params (string Key, string Value)[] settings)
    {
        await using var instance = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:OrderService", connectionString);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

        _ = instance.Services;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);

        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<ProductRow>> ReadProductsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT id, name, unit_price, currency, available_quantity FROM products", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        var rows = new List<ProductRow>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(new ProductRow(reader.GetGuid(0), reader.GetString(1), reader.GetDecimal(2), reader.GetString(3), reader.GetInt32(4)));
        }

        return rows;
    }

    // The columns as stored, so a value written to the wrong column is caught.
    private sealed record ProductRow(Guid Id, string Name, decimal UnitPrice, string Currency, int AvailableQuantity)
    {
        public static ProductRow From(Product product) =>
            new(product.Id, product.Name, product.UnitPrice.Amount, product.UnitPrice.Currency.Code, product.AvailableQuantity);
    }
}
