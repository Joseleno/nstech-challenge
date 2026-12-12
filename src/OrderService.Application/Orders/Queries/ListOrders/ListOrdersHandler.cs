using OrderService.Application.Abstractions;
using OrderService.Application.Auth;
using OrderService.Domain.Common;

namespace OrderService.Application.Orders.Queries.ListOrders;

public sealed class ListOrdersHandler(IOrderQueries queries)
{
    public async Task<Result<OrderPage>> HandleAsync(ListOrdersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // Filtering by another customer is refused, not answered with an empty page: the request itself is not allowed.
        if (query.CustomerId is { } customerId && !query.Requester.CanActFor(customerId))
        {
            return Result.Failure<OrderPage>(AuthErrors.Forbidden);
        }

        // Without a customerId, a customer still sees only their own orders, and an admin sees everyone's.
        var filter = new OrderListFilter(query.CustomerId ?? query.Requester.CustomerScope, query.Status, query.From, query.To);

        return Result.Success(await queries.ListAsync(filter, query.Page, query.PageSize, cancellationToken));
    }
}
