namespace OrderService.Application.Products.Queries.ListProducts;

public sealed record ProductDto(Guid Id, string Name, decimal UnitPrice, string Currency, int AvailableQuantity);
