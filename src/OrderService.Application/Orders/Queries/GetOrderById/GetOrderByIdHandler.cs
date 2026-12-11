using OrderService.Application.Abstractions;
using OrderService.Domain.Common;
using OrderService.Domain.Orders;

namespace OrderService.Application.Orders.Queries.GetOrderById;

public sealed class GetOrderByIdHandler(IOrderQueries queries)
{
    // Another customer's order answers as not found, so a customer cannot learn which Ids exist.
    public async Task<Result<OrderDto>> HandleAsync(GetOrderByIdQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var order = await queries.GetByIdAsync(query.OrderId, query.Requester.CustomerScope, cancellationToken);

        return order is null
            ? Result.Failure<OrderDto>(OrderErrors.NotFound(query.OrderId))
            : Result.Success(order);
    }
}
