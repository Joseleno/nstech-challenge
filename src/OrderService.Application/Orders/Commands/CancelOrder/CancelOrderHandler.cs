using OrderService.Application.Abstractions;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Commands.CancelOrder;

public sealed class CancelOrderHandler(
    IOrderRepository orders,
    IStockGateway stock,
    IOrderQueries queries,
    ITransactionRunner transactionRunner)
{
    public async Task<Result<OrderDto>> HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settled = await TryCancelAsync(command, cancellationToken);

        // Another request changed the status between the read and the UPDATE: decide once more on the order as it is now.
        // The status only moves forward, so a second loss means another cancellation won, and the order is already Canceled.
        if (settled.IsSuccess && !settled.Value)
        {
            settled = await TryCancelAsync(command, cancellationToken);
        }

        if (settled.IsFailure)
        {
            return Result.Failure<OrderDto>(settled.Error);
        }

        var order = await queries.GetByIdAsync(command.OrderId, customerId: null, cancellationToken)
            ?? throw new InvalidOperationException($"Order '{command.OrderId}' was not found right after it was canceled.");

        return Result.Success(order);
    }

    // Success(true): settled, written now or with nothing to write. Success(false): another request changed the status
    // first and this one wrote nothing, so the caller decides again.
    private async Task<Result<bool>> TryCancelAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetWithItemsAsync(command.OrderId, cancellationToken);
        if (order is null || !command.Requester.CanActFor(order.CustomerId))
        {
            return Result.Failure<bool>(OrderErrors.NotFound(command.OrderId));
        }

        var transition = order.Cancel();
        if (transition.IsFailure)
        {
            return Result.Failure<bool>(transition.Error);
        }

        if (!transition.Value.ChangesStatus)
        {
            return Result.Success(true);
        }

        return await transactionRunner.ExecuteAsync(
            async ct =>
            {
                if (!await orders.TryChangeStatusAsync(order.Id, transition.Value.From, transition.Value.To, ct))
                {
                    return Result.Success(false);
                }

                // The order says whether this cancellation gives the stock back: only out of Confirmed, never for an
                // order whose stock was not taken. Only the request that changed the status gets here, so never twice.
                if (transition.Value.ReturnsStock)
                {
                    await stock.IncreaseAsync(order.Items, ct);
                }

                return Result.Success(true);
            },
            cancellationToken);
    }
}
