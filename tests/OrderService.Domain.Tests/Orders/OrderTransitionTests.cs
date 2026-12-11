using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Domain.Tests.Orders;

public sealed class OrderTransitionTests
{
    [Fact]
    public void Confirm_WhenPlaced_ConfirmsOrder()
    {
        var order = CreatePlacedOrder();

        var result = order.Confirm();

        result.Value.ShouldBe(new StatusTransition(OrderStatus.Placed, OrderStatus.Confirmed));
        order.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public void Confirm_WhenConfirmed_ReturnsTransitionWithoutChange()
    {
        var order = CreatePlacedOrder();
        order.Confirm();

        var result = order.Confirm();

        result.Value.ShouldBe(new StatusTransition(OrderStatus.Confirmed, OrderStatus.Confirmed));
        result.Value.ChangesStatus.ShouldBeFalse();
    }

    [Fact]
    public void Confirm_WhenCanceled_ReturnsInvalidTransitionError()
    {
        var order = CreatePlacedOrder();
        order.Cancel();

        var result = order.Confirm();

        result.Error.ShouldBe(OrderErrors.InvalidTransition(OrderStatus.Canceled, OrderStatus.Confirmed));
        order.Status.ShouldBe(OrderStatus.Canceled);
    }

    [Fact]
    public void Cancel_WhenPlaced_CancelsOrder()
    {
        var order = CreatePlacedOrder();

        var result = order.Cancel();

        result.Value.ShouldBe(new StatusTransition(OrderStatus.Placed, OrderStatus.Canceled));
        order.Status.ShouldBe(OrderStatus.Canceled);
    }

    [Fact]
    public void Cancel_WhenConfirmed_CancelsOrder()
    {
        var order = CreatePlacedOrder();
        order.Confirm();

        var result = order.Cancel();

        result.Value.ShouldBe(new StatusTransition(OrderStatus.Confirmed, OrderStatus.Canceled));
        result.Value.ChangesStatus.ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Canceled);
    }

    [Fact]
    public void Cancel_WhenCanceled_ReturnsTransitionWithoutChange()
    {
        var order = CreatePlacedOrder();
        order.Cancel();

        var result = order.Cancel();

        result.Value.ShouldBe(new StatusTransition(OrderStatus.Canceled, OrderStatus.Canceled));
        result.Value.ChangesStatus.ShouldBeFalse();
    }

    private static Order CreatePlacedOrder()
    {
        var product = Product.Create(Guid.CreateVersion7(), "Product", new Money(10m, Currency.From("BRL")), availableQuantity: 10);

        return Order.Place(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Currency.From("BRL"),
            [new RequestedItem(product.Id, 1)],
            [product],
            new DateTimeOffset(2026, 12, 11, 15, 4, 5, TimeSpan.Zero)).Value;
    }
}
