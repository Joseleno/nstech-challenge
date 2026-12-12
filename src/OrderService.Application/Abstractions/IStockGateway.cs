using OrderService.Domain.Orders;

namespace OrderService.Application.Abstractions;

// Changes stock with conditional UPDATEs, never by loading products.
public interface IStockGateway
{
    // Takes the quantity of every item and stops at the first product without enough stock, which it returns (null when
    // every item was taken). The items taken before that product stay taken: call it inside ITransactionRunner and
    // return a failure, so the rollback gives them back.
    Task<Guid?> TryDecreaseAsync(IEnumerable<OrderItem> items, CancellationToken cancellationToken);

    Task IncreaseAsync(IEnumerable<OrderItem> items, CancellationToken cancellationToken);
}
