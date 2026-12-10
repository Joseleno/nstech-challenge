using OrderService.Domain.Common;

namespace OrderService.Domain.Products;

public sealed class Product
{
    private Product(Guid id, string name, Money unitPrice, int availableQuantity)
    {
        Id = id;
        Name = name;
        UnitPrice = unitPrice;
        AvailableQuantity = availableQuantity;
    }

    // Used by EF Core, which cannot pass a complex property such as UnitPrice through a constructor
    // and fills every property after creating the instance.
    private Product()
    {
        Name = null!;
        UnitPrice = null!;
    }

    public Guid Id { get; }

    public string Name { get; }

    public Money UnitPrice { get; }

    public int AvailableQuantity { get; }

    public static Product Create(Guid id, string name, Money unitPrice, int availableQuantity)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Product id must not be empty.", nameof(id));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(unitPrice);
        ArgumentOutOfRangeException.ThrowIfNegative(availableQuantity);

        return new Product(id, name, unitPrice, availableQuantity);
    }
}
