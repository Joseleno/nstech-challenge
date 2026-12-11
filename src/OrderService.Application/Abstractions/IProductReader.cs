using OrderService.Domain.Products;

namespace OrderService.Application.Abstractions;

public interface IProductReader
{
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
