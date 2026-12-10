using OrderService.Domain.Common;
using OrderService.Domain.Products;

namespace OrderService.Domain.Tests.Products;

public sealed class ProductTests
{
    private static readonly Money Price = new(25.90m, Currency.From("BRL"));

    [Fact]
    public void Create_WithValidData_KeepsValues()
    {
        var id = Guid.CreateVersion7();

        var product = Product.Create(id, "Keyboard", Price, availableQuantity: 10);

        product.Id.ShouldBe(id);
        product.Name.ShouldBe("Keyboard");
        product.UnitPrice.ShouldBe(Price);
        product.AvailableQuantity.ShouldBe(10);
    }

    [Fact]
    public void Create_WithZeroAvailableQuantity_KeepsZero()
    {
        var product = Product.Create(Guid.CreateVersion7(), "Keyboard", Price, availableQuantity: 0);

        product.AvailableQuantity.ShouldBe(0);
    }

    [Fact]
    public void Create_WithEmptyId_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => Product.Create(Guid.Empty, "Keyboard", Price, availableQuantity: 10));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankName_ThrowsArgumentException(string name)
    {
        Should.Throw<ArgumentException>(() => Product.Create(Guid.CreateVersion7(), name, Price, availableQuantity: 10));
    }

    [Fact]
    public void Create_WithNullUnitPrice_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => Product.Create(Guid.CreateVersion7(), "Keyboard", null!, availableQuantity: 10));
    }

    [Fact]
    public void Create_WithNegativeAvailableQuantity_ThrowsArgumentOutOfRangeException()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Product.Create(Guid.CreateVersion7(), "Keyboard", Price, availableQuantity: -1));
    }
}
