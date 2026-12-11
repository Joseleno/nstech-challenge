using OrderService.Application.Abstractions;

namespace OrderService.Application.Products.Queries.ListProducts;

public sealed class ListProductsHandler(IProductQueries queries)
{
    public Task<IReadOnlyList<ProductDto>> HandleAsync(CancellationToken cancellationToken) => queries.ListAsync(cancellationToken);
}
