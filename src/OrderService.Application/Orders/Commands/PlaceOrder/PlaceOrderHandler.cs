using OrderService.Application.Abstractions;
using OrderService.Application.Auth;
using OrderService.Application.Orders.Queries.GetOrderById;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

public sealed class PlaceOrderHandler(
    IProductReader products,
    IOrderRepository orders,
    IOrderQueries queries,
    ITransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<Result<OrderDto>> HandleAsync(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!command.Requester.CanActFor(command.CustomerId))
        {
            return Result.Failure<OrderDto>(AuthErrors.Forbidden);
        }

        var placed = await transactionRunner.ExecuteAsync(
            async ct =>
            {
                var productIds = command.Items.Select(item => item.ProductId).Distinct().ToList();
                var orderProducts = await products.GetByIdsAsync(productIds, ct);

                var result = Order.Place(
                    Guid.CreateVersion7(), command.CustomerId, command.Currency, command.Items, orderProducts, timeProvider.GetUtcNow());

                if (result.IsSuccess)
                {
                    orders.Add(result.Value);
                }

                return result;
            },
            cancellationToken);

        if (placed.IsFailure)
        {
            return Result.Failure<OrderDto>(placed.Error);
        }

        // Read back after the commit, the same way GET /orders/{id} reads it, so both return the same order.
        var order = await queries.GetByIdAsync(placed.Value.Id, customerId: null, cancellationToken)
            ?? throw new InvalidOperationException($"Order '{placed.Value.Id}' was not found right after it was placed.");

        return Result.Success(order);
    }
}
