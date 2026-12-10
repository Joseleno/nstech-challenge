using OrderService.Domain.Common;
using OrderService.Domain.Products;

namespace OrderService.Infrastructure.Persistence.DemoData;

public static class DemoProducts
{
    public static IReadOnlyList<Product> Create()
    {
        var brl = Currency.From("BRL");

        return
        [
            Product.Create(Guid.Parse("01970000-0000-7000-8000-000000000001"), "Mechanical keyboard", new Money(349.90m, brl), availableQuantity: 50),
            Product.Create(Guid.Parse("01970000-0000-7000-8000-000000000002"), "Wireless mouse", new Money(129.90m, brl), availableQuantity: 100),
            Product.Create(Guid.Parse("01970000-0000-7000-8000-000000000003"), "27-inch monitor", new Money(1899.00m, brl), availableQuantity: 10),
            Product.Create(Guid.Parse("01970000-0000-7000-8000-000000000004"), "USB-C dock", new Money(499.00m, brl), availableQuantity: 1),
        ];
    }
}
