using OrderService.Domain.Common;

namespace OrderService.Domain.Products;

public static class ProductErrors
{
    public static Error NotFound(Guid productId) =>
        new("Product.NotFound", $"Product '{productId}' was not found.", ErrorType.Rule);
}
