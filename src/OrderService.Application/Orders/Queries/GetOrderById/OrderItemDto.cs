namespace OrderService.Application.Orders.Queries.GetOrderById;

// Calculated here, not in SQL: PostgreSQL multiplies numeric(18,2) by numeric(18,2) into four decimal places.
public sealed record OrderItemDto(Guid ProductId, decimal UnitPrice, int Quantity)
{
    public decimal LineTotal => UnitPrice * Quantity;
}
