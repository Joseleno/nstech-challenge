namespace OrderService.Domain.Orders;

// What a confirmation or a cancellation did to the order, and what it means for the stock: confirming a placed order
// takes the stock, and canceling a confirmed one gives it back. Any other transition leaves the stock alone.
public sealed record StatusTransition(OrderStatus From, OrderStatus To)
{
    public bool ChangesStatus => From != To;

    public bool TakesStock => From == OrderStatus.Placed && To == OrderStatus.Confirmed;

    public bool ReturnsStock => From == OrderStatus.Confirmed && To == OrderStatus.Canceled;
}
