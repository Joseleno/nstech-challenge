namespace OrderService.Application.Abstractions;

// Idempotency keys of order creation, written in the same transaction as the order.
public interface IIdempotencyStore
{
    // INSERT ... ON CONFLICT DO NOTHING: false when the key already exists. When another transaction has inserted the
    // same key and not finished yet, this waits for it: if it commits, this returns false; if it rolls back, this inserts.
    Task<bool> TryAddAsync(IdempotencyRecord record, CancellationToken cancellationToken);

    Task<IdempotencyRecord?> FindAsync(string principalId, string key, CancellationToken cancellationToken);
}
