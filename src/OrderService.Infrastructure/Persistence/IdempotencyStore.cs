using Microsoft.EntityFrameworkCore;
using OrderService.Application.Abstractions;

namespace OrderService.Infrastructure.Persistence;

internal sealed class IdempotencyStore(OrderServiceDbContext dbContext) : IIdempotencyStore
{
    public async Task<bool> TryAddAsync(IdempotencyRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);

        var inserted = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO idempotency_keys (principal_id, idempotency_key, request_hash, order_id)
            VALUES ({record.PrincipalId}, {record.Key}, {record.RequestHash}, {record.OrderId})
            ON CONFLICT (principal_id, idempotency_key) DO NOTHING
            """,
            cancellationToken);

        return inserted == 1;
    }

    public Task<IdempotencyRecord?> FindAsync(string principalId, string key, CancellationToken cancellationToken) =>
        dbContext.Set<IdempotencyRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(record => record.PrincipalId == principalId && record.Key == key, cancellationToken);
}
