namespace OrderService.Domain.Orders;

// Draft is part of the status list, but an order is created already Placed: there is no draft step.
public enum OrderStatus
{
    Draft,
    Placed,
    Confirmed,
    Canceled,
}
