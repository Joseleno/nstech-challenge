using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Application.Abstractions;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Infrastructure;

public static class DependencyInjection
{
    private const string ConnectionStringName = "OrderService";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.AddDbContextPool<OrderServiceDbContext>(options =>
            options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention());

        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IProductReader, ProductReader>();
        services.AddScoped<IOrderQueries, OrderQueries>();
        services.AddScoped<IProductQueries, ProductQueries>();
        services.AddScoped<IStockGateway, StockGateway>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();
        services.AddScoped<ITransactionRunner, EfTransactionRunner>();

        services.AddHealthChecks().AddDbContextCheck<OrderServiceDbContext>();
        services.AddHostedService<DatabaseInitializer>();

        return services;
    }
}
