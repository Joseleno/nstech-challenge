using OrderService.Application.Abstractions;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;
using OrderService.Domain.Products;

namespace OrderService.Application.Orders.Commands.ConfirmOrder;

public sealed class ConfirmOrderHandler(
    IOrderRepository orders,
    IStockGateway stock,
    IOrderQueries queries,
    ITransactionRunner transactionRunner)
{
    public async Task<Result<OrderDto>> HandleAsync(ConfirmOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settled = await TryConfirmAsync(command, cancellationToken);

        // Another request changed the status between the read and the UPDATE. Deciding once more on the order as it is now
        // is enough: the status only moves forward, so it is Confirmed (200) or Canceled (409), and nothing is written.
        if (settled.IsSuccess && !settled.Value)
        {
            settled = await TryConfirmAsync(command, cancellationToken);
        }

        if (settled.IsFailure)
        {
            return Result.Failure<OrderDto>(settled.Error);
        }

        var order = await queries.GetByIdAsync(command.OrderId, customerId: null, cancellationToken)
            ?? throw new InvalidOperationException($"Order '{command.OrderId}' was not found right after it was confirmed.");

        return Result.Success(order);
    }

    // Success(true): settled, written now or with nothing to write. Success(false): another request changed the status
    // first and this one wrote nothing, so the caller decides again.
    private async Task<Result<bool>> TryConfirmAsync(ConfirmOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await orders.GetWithItemsAsync(command.OrderId, cancellationToken);
        if (order is null || !command.Requester.CanActFor(order.CustomerId))
        {
            return Result.Failure<bool>(OrderErrors.NotFound(command.OrderId));
        }

        var transition = order.Confirm();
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
                // Status before stock: of concurrent confirmations of this order, only the one that changes the status
                // reaches the stock, so the stock is taken once.
                if (!await orders.TryChangeStatusAsync(order.Id, transition.Value.From, transition.Value.To, ct))
                {
                    return Result.Success(false);
                }

                if (transition.Value.TakesStock)
                {
                    var missingProduct = await stock.TryDecreaseAsync(order.Items, ct);

                    // The failure rolls back the status change and the items already taken.
                    if (missingProduct is not null)
                    {
                        return Result.Failure<bool>(StockErrors.NoLongerAvailable(missingProduct.Value));
                    }
                }

                return Result.Success(true);
            },
            cancellationToken);
    }
}
