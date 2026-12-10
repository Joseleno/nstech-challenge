using Microsoft.EntityFrameworkCore;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence;

public sealed class OrderServiceDbContext(DbContextOptions<OrderServiceDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderServiceDbContext).Assembly);
}
