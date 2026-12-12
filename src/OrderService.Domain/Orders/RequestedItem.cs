namespace OrderService.Domain.Orders;

public sealed record RequestedItem(Guid ProductId, int Quantity)
{
    // One line per product, in ProductId order: the same request, in any order or with repeated lines, consolidates
    // into the same items. Placing an order and the idempotency fingerprint both rely on that.
    public static IReadOnlyList<RequestedItem> Consolidate(IEnumerable<RequestedItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        return
        [.. items
            .GroupBy(item => item.ProductId)
            .Select(group => new RequestedItem(group.Key, group.Sum(item => item.Quantity)))
            .OrderBy(item => item.ProductId)];
    }
}
