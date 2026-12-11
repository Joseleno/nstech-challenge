using OrderService.Application.Abstractions;
using OrderService.Domain.Common;

namespace OrderService.Infrastructure.Persistence;

// The DbContext is already the unit of work; this only puts an explicit transaction around it,
// so conditional UPDATEs that run immediately and the tracked changes commit or roll back together.
internal sealed class EfTransactionRunner(OrderServiceDbContext dbContext) : ITransactionRunner
{
    public async Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);

        // Disposing without a commit rolls back: a failed result, or an exception from the work or from SaveChanges.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var committed = false;

        try
        {
            var result = await work(cancellationToken);

            if (result.IsSuccess)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                committed = true;
            }

            return result;
        }
        finally
        {
            // The rollback undoes the database, not the change tracker: whatever the work added would be
            // saved by the next call in the same scope.
            if (!committed)
            {
                dbContext.ChangeTracker.Clear();
            }
        }
    }
}
