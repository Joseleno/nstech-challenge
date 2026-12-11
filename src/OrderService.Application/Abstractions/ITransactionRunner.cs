using OrderService.Domain.Common;

namespace OrderService.Application.Abstractions;

// The only transaction boundary: a failed result or an exception rolls everything back, a success saves and commits.
public interface ITransactionRunner
{
    Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);
}
