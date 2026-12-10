using Microsoft.EntityFrameworkCore;

namespace OrderService.Infrastructure.Persistence;

public sealed class OrderServiceDbContext(DbContextOptions<OrderServiceDbContext> options) : DbContext(options);
