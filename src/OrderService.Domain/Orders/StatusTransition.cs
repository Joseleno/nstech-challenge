namespace OrderService.Domain.Orders;

public sealed record StatusTransition(OrderStatus From, OrderStatus To)
{
    public bool ChangesStatus => From != To;
}
