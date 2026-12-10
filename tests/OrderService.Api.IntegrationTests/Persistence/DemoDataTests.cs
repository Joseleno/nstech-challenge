using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Infrastructure.Persistence.DemoData;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class DemoDataTests(ApiFactory factory)
{
    [Fact]
    public async Task Startup_WithDemoDataEnabledTwice_InsertsDemoProductsOnce()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();

        await StartAsync(connectionString, seedDemoData: true);
        await StartAsync(connectionString, seedDemoData: true);

        var count = await CountProductsAsync(connectionString);
        count.ShouldBe(DemoProducts.Create().Count);
    }

    [Fact]
    public async Task Startup_WithDemoDataOnSeveralInstancesAtOnce_InsertsDemoProductsOnce()
    {
        var connectionString = factory.CreateIsolatedDatabaseConnectionString();
        await StartAsync(connectionString, seedDemoData: false);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            Task.Run(() => StartAsync(connectionString, seedDemoData: true), TestContext.Current.CancellationToken)));

        var count = await CountProductsAsync(connectionString);
        count.ShouldBe(DemoProducts.Create().Count);
    }

    private async Task StartAsync(string connectionString, bool seedDemoData)
    {
        await using var instance = factory.WithWebHostBuilder(builder =>
            builder
                .UseSetting("ConnectionStrings:OrderService", connectionString)
                .UseSetting("Database:SeedDemoData", seedDemoData ? "true" : "false"));

        _ = instance.Services;
    }

    private static async Task<long> CountProductsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM products", connection);

        return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
