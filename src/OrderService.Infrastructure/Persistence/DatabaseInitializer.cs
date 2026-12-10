using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderService.Infrastructure.Persistence.DemoData;

namespace OrderService.Infrastructure.Persistence;

internal sealed partial class DatabaseInitializer(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var migrate = IsEnabled("Database:MigrateOnStartup");
        var seedDemoData = IsEnabled("Database:SeedDemoData");

        if (!migrate && !seedDemoData)
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OrderServiceDbContext>();

        if (migrate)
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
            LogSchemaUpToDate(logger);
        }

        if (seedDemoData)
        {
            var inserted = await SeedDemoProductsAsync(dbContext, cancellationToken);
            LogDemoProductsSeeded(logger, inserted);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private bool IsEnabled(string key) => bool.TryParse(configuration[key], out var enabled) && enabled;

    // ON CONFLICT keeps the seed idempotent, even with several instances starting at once,
    // and never resets stock that orders already changed.
    private static async Task<int> SeedDemoProductsAsync(OrderServiceDbContext dbContext, CancellationToken cancellationToken)
    {
        var inserted = 0;

        foreach (var product in DemoProducts.Create())
        {
            inserted += await dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO products (id, name, unit_price, currency, available_quantity)
                VALUES ({product.Id}, {product.Name}, {product.UnitPrice.Amount}, {product.UnitPrice.Currency.Code}, {product.AvailableQuantity})
                ON CONFLICT (id) DO NOTHING
                """,
                cancellationToken);
        }

        return inserted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database schema is up to date")]
    private static partial void LogSchemaUpToDate(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo products seeded: {Inserted} inserted")]
    private static partial void LogDemoProductsSeeded(ILogger logger, int inserted);
}
