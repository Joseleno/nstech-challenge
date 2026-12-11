using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Domain.Tests.Orders;

public sealed class OrderPlaceTests
{
    private static readonly Currency Brl = Currency.From("BRL");
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 15, 4, 5, TimeSpan.Zero);

    [Fact]
    public void Place_WithValidItems_CreatesPlacedOrder()
    {
        var id = Guid.CreateVersion7();
        var customerId = Guid.CreateVersion7();
        var keyboard = CreateProduct();

        var result = Order.Place(id, customerId, Brl, [new RequestedItem(keyboard.Id, 1)], [keyboard], Now);

        var order = result.Value;
        order.Id.ShouldBe(id);
        order.CustomerId.ShouldBe(customerId);
        order.Currency.ShouldBe(Brl);
        order.Status.ShouldBe(OrderStatus.Placed);
        order.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Place_WithValidItems_CopiesProductPriceToItems()
    {
        var keyboard = CreateProduct(price: 349.90m);

        var order = Place([new RequestedItem(keyboard.Id, 2)], [keyboard]).Value;

        var item = order.Items.ShouldHaveSingleItem();
        item.ProductId.ShouldBe(keyboard.Id);
        item.UnitPrice.ShouldBe(349.90m);
        item.Quantity.ShouldBe(2);
        item.LineTotal.ShouldBe(699.80m);
    }

    [Fact]
    public void Place_WithSeveralItems_CalculatesTotal()
    {
        var keyboard = CreateProduct(price: 349.90m);
        var mouse = CreateProduct(price: 129.90m);

        var order = Place([new RequestedItem(keyboard.Id, 2), new RequestedItem(mouse.Id, 3)], [keyboard, mouse]).Value;

        order.Total.ShouldBe(new Money(1089.50m, Brl));
    }

    [Fact]
    public void Place_WithRepeatedProduct_ConsolidatesQuantities()
    {
        var keyboard = CreateProduct();

        var order = Place([new RequestedItem(keyboard.Id, 2), new RequestedItem(keyboard.Id, 3)], [keyboard]).Value;

        order.Items.ShouldHaveSingleItem().Quantity.ShouldBe(5);
    }

    [Fact]
    public void Place_WithEmptyItems_ReturnsEmptyItemsError()
    {
        var result = Place([], []);

        result.Error.ShouldBe(OrderErrors.EmptyItems);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Place_WithNonPositiveQuantity_ReturnsInvalidQuantityError(int quantity)
    {
        var keyboard = CreateProduct();

        var result = Place([new RequestedItem(keyboard.Id, quantity)], [keyboard]);

        result.Error.ShouldBe(OrderErrors.InvalidQuantity);
    }

    [Fact]
    public void Place_WithNonPositiveQuantityInRepeatedProduct_ReturnsInvalidQuantityError()
    {
        var keyboard = CreateProduct();

        var result = Place([new RequestedItem(keyboard.Id, 5), new RequestedItem(keyboard.Id, -2)], [keyboard]);

        result.Error.ShouldBe(OrderErrors.InvalidQuantity);
    }

    [Fact]
    public void Place_WithUnknownProduct_ReturnsProductNotFoundErrorForThatProduct()
    {
        var keyboard = CreateProduct();
        var unknownId = Guid.CreateVersion7();

        var result = Place([new RequestedItem(keyboard.Id, 1), new RequestedItem(unknownId, 1)], [keyboard]);

        result.Error.ShouldBe(ProductErrors.NotFound(unknownId));
    }

    [Fact]
    public void Place_WithProductInAnotherCurrency_ReturnsCurrencyMismatchErrorForThatProduct()
    {
        var keyboard = CreateProduct();
        var dollarProduct = CreateProduct(currency: "USD");

        var result = Place([new RequestedItem(keyboard.Id, 1), new RequestedItem(dollarProduct.Id, 1)], [keyboard, dollarProduct]);

        result.Error.ShouldBe(OrderErrors.CurrencyMismatch(dollarProduct.Id));
    }

    [Fact]
    public void Place_WithQuantityAboveStock_ReturnsStockInsufficientErrorForThatProduct()
    {
        var keyboard = CreateProduct();
        var mouse = CreateProduct(stock: 3);

        var result = Place([new RequestedItem(keyboard.Id, 1), new RequestedItem(mouse.Id, 4)], [keyboard, mouse]);

        result.Error.ShouldBe(StockErrors.Insufficient(mouse.Id));
    }

    [Fact]
    public void Place_WithQuantityEqualToStock_Succeeds()
    {
        var keyboard = CreateProduct(stock: 3);

        var result = Place([new RequestedItem(keyboard.Id, 3)], [keyboard]);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Place_WithRepeatedProductAboveStockOnceConsolidated_ReturnsStockInsufficientError()
    {
        var keyboard = CreateProduct(stock: 3);

        var result = Place([new RequestedItem(keyboard.Id, 2), new RequestedItem(keyboard.Id, 2)], [keyboard]);

        result.Error.ShouldBe(StockErrors.Insufficient(keyboard.Id));
    }

    [Fact]
    public void Place_WithCreatedAtBelowMicroseconds_TruncatesToMicroseconds()
    {
        var keyboard = CreateProduct();
        var createdAt = Now.AddTicks(1234567);

        var order = Order.Place(Guid.CreateVersion7(), Guid.CreateVersion7(), Brl, [new RequestedItem(keyboard.Id, 1)], [keyboard], createdAt).Value;

        order.CreatedAt.ShouldBe(Now.AddTicks(1234560));
    }

    [Fact]
    public void Place_WithCreatedAtInAnotherOffset_KeepsItInUtc()
    {
        var keyboard = CreateProduct();
        var createdAt = new DateTimeOffset(2026, 12, 11, 12, 4, 5, TimeSpan.FromHours(-3));

        var order = Order.Place(Guid.CreateVersion7(), Guid.CreateVersion7(), Brl, [new RequestedItem(keyboard.Id, 1)], [keyboard], createdAt).Value;

        order.CreatedAt.Offset.ShouldBe(TimeSpan.Zero);
        order.CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Place_WithEmptyId_ThrowsArgumentException()
    {
        var keyboard = CreateProduct();

        Should.Throw<ArgumentException>(() =>
            Order.Place(Guid.Empty, Guid.CreateVersion7(), Brl, [new RequestedItem(keyboard.Id, 1)], [keyboard], Now));
    }

    [Fact]
    public void Place_WithEmptyCustomerId_ThrowsArgumentException()
    {
        var keyboard = CreateProduct();

        Should.Throw<ArgumentException>(() =>
            Order.Place(Guid.CreateVersion7(), Guid.Empty, Brl, [new RequestedItem(keyboard.Id, 1)], [keyboard], Now));
    }

    private static Result<Order> Place(IReadOnlyCollection<RequestedItem> items, IReadOnlyCollection<Product> products) =>
        Order.Place(Guid.CreateVersion7(), Guid.CreateVersion7(), Brl, items, products, Now);

    private static Product CreateProduct(decimal price = 10m, string currency = "BRL", int stock = 100) =>
        Product.Create(Guid.CreateVersion7(), "Product", new Money(price, Currency.From(currency)), stock);
}
