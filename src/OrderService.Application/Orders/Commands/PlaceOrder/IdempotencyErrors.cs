using OrderService.Domain.Common;

namespace OrderService.Application.Orders.Commands.PlaceOrder;

public static class IdempotencyErrors
{
    public static readonly Error KeyReused =
        new("Idempotency.KeyReused", "This Idempotency-Key was already used for a different order request.", ErrorType.Rule);
}
