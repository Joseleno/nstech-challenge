namespace OrderService.Domain.Orders;

public sealed record RequestedItem(Guid ProductId, int Quantity);
