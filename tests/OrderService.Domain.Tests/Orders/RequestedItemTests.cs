using OrderService.Domain.Orders;

namespace OrderService.Domain.Tests.Orders;

public sealed class RequestedItemTests
{
    private static readonly Guid First = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Second = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public void Consolidate_WithRepeatedProduct_SumsItsQuantities()
    {
        var consolidated = RequestedItem.Consolidate([new(First, 2), new(First, 3)]);

        consolidated.ShouldBe([new RequestedItem(First, 5)]);
    }

    [Fact]
    public void Consolidate_WithItemsInAnyOrder_ReturnsThemOrderedByProductId()
    {
        var consolidated = RequestedItem.Consolidate([new(Second, 1), new(First, 4), new(Second, 2)]);

        consolidated.ShouldBe([new RequestedItem(First, 4), new RequestedItem(Second, 3)]);
    }
}
