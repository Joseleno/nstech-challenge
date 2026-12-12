namespace OrderService.Application.Orders.Queries.ListOrders;

public sealed record OrderPage(IReadOnlyList<OrderSummaryDto> Items, int Page, int PageSize, int TotalCount);
