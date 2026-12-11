using OrderService.Application.Products.Queries.ListProducts;

namespace OrderService.Application.Abstractions;

public interface IProductQueries
{
    Task<IReadOnlyList<ProductDto>> ListAsync(CancellationToken cancellationToken);
}
