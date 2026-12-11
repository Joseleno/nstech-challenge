using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;
using OrderService.Application.Products.Queries.ListProducts;

namespace OrderService.Infrastructure.Persistence;

internal sealed class ProductQueries(OrderServiceDbContext dbContext) : IProductQueries
{
    public async Task<IReadOnlyList<ProductDto>> ListAsync(CancellationToken cancellationToken) =>
        await dbContext.Products
            .AsNoTracking()
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .Select(product => new ProductDto(
                product.Id,
                product.Name,
                product.UnitPrice.Amount,
                product.UnitPrice.Currency.Code,
                product.AvailableQuantity))
            .ToListAsync(cancellationToken);
}
