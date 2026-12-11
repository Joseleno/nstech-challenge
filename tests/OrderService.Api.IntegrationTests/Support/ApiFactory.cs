using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrderService.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace OrderService.Api.IntegrationTests.Support;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Different values, so a token with issuer and audience swapped is caught.
    public const string JwtIssuer = "order-service-tests-issuer";

    public const string JwtAudience = "order-service-tests-audience";

    public const string JwtSigningKey = "signing-key-for-integration-tests-only-0123456789";

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async ValueTask InitializeAsync() => await _database.StartAsync();

    // A database of its own in the same container, for tests that must not leave data in the shared one.
    public string CreateIsolatedDatabaseConnectionString() =>
        new NpgsqlConnectionStringBuilder(_database.GetConnectionString()) { Database = $"test_{Guid.NewGuid():N}" }.ConnectionString;

    // One scope per call, like one request: each call gets its own DbContext.
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();

        return await action(scope.ServiceProvider);
    }

    public Task<T> WithDbContextAsync<T>(Func<OrderServiceDbContext, Task<T>> action) =>
        WithScopeAsync(services => action(services.GetRequiredService<OrderServiceDbContext>()));

    // "Testing" keeps appsettings.Development.json (which points to localhost) out of the test host.
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:OrderService", _database.GetConnectionString())
            .UseSetting("Database:MigrateOnStartup", "true")
            .UseSetting("Jwt:Issuer", JwtIssuer)
            .UseSetting("Jwt:Audience", JwtAudience)
            .UseSetting("Jwt:SigningKey", JwtSigningKey);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
