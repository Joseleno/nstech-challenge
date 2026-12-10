using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderService.Api.IntegrationTests.Support;

namespace OrderService.Api.IntegrationTests.Health;

[Collection(ApiCollectionDefinition.Name)]
public sealed class HealthEndpointsTests(ApiFactory factory)
{
    [Fact]
    public async Task Live_WhenProcessIsRunning_ReturnsOk()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Live_WhenDatabaseIsUnreachable_ReturnsOk()
    {
        await using var factoryWithoutDatabase = CreateFactoryWithUnreachableDatabase();
        using var client = factoryWithoutDatabase.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_WhenDatabaseIsReachable_ReturnsOk()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_WhenDatabaseIsUnreachable_ReturnsServiceUnavailable()
    {
        await using var factoryWithoutDatabase = CreateFactoryWithUnreachableDatabase();
        using var client = factoryWithoutDatabase.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    private WebApplicationFactory<Program> CreateFactoryWithUnreachableDatabase() =>
        factory.WithWebHostBuilder(builder =>
            builder
                .UseSetting(
                    "ConnectionStrings:OrderService",
                    "Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2")
                .UseSetting("Database:MigrateOnStartup", "false"));
}
