using OrderService.Application.Abstractions;
using OrderService.Application.Auth;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

public sealed class PlaceOrderHandler(
    IProductReader products,
    IOrderRepository orders,
    IIdempotencyStore idempotencyKeys,
    IOrderQueries queries,
    ITransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<Result<PlacedOrder>> HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!command.Requester.CanActFor(command.CustomerId))
        {
            return Result.Failure<PlacedOrder>(AuthErrors.Forbidden);
        }

        // The Id exists before the order, so the idempotency key can point to it in the same transaction.
        var orderId = Guid.CreateVersion7();

        var placement = await transactionRunner.ExecuteAsync(
            async ct =>
            {
                if (command.IdempotencyKey is not null)
                {
                    var record = new IdempotencyRecord(
                        command.Requester.UserId.ToString(), command.IdempotencyKey, RequestFingerprint.Of(command), orderId);

                    if (!await idempotencyKeys.TryAddAsync(record, ct))
                    {
                        return await ReplayAsync(record, ct);
                    }
                }

                // A failure here rolls back the key as well, so the same key can be sent again.
                return await PlaceAsync(command, orderId, ct);
            },
            cancellationToken);

        if (placement.IsFailure)
        {
            return Result.Failure<PlacedOrder>(placement.Error);
        }

        // Read after the commit, the same way GET /orders/{id} reads it. A replay shows the order as it is now.
        var order = await queries.GetByIdAsync(placement.Value.OrderId, customerId: null, cancellationToken)
            ?? throw new InvalidOperationException($"Order '{placement.Value.OrderId}' was not found right after it was placed.");

        return Result.Success(new PlacedOrder(order, placement.Value.Replayed));
    }

    private async Task<Result<Placement>> PlaceAsync(PlaceOrderCommand command, Guid orderId, CancellationToken cancellationToken)
    {
        var productIds = command.Items.Select(item => item.ProductId).Distinct().ToList();
        var orderProducts = await products.GetByIdsAsync(productIds, cancellationToken);

        var placed = Order.Place(
            orderId, command.CustomerId, command.Currency, command.Items, orderProducts, timeProvider.GetUtcNow());

        if (placed.IsFailure)
        {
            return Result.Failure<Placement>(placed.Error);
        }

        orders.Add(placed.Value);

        return Result.Success(new Placement(orderId, Replayed: false));
    }

    private async Task<Result<Placement>> ReplayAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        var stored = await idempotencyKeys.FindAsync(record.PrincipalId, record.Key, cancellationToken)
            ?? throw new InvalidOperationException($"Idempotency key '{record.Key}' was not inserted, and it was not found either.");

        return stored.RequestHash.AsSpan().SequenceEqual(record.RequestHash)
            ? Result.Success(new Placement(stored.OrderId, Replayed: true))
            : Result.Failure<Placement>(IdempotencyErrors.KeyReused);
    }

    private sealed record Placement(Guid OrderId, bool Replayed);
}
