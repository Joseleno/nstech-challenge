using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.IntegrationTests.Support;

internal static class RaceExtensions
{
    // Makes a request lose a race on purpose. The winner writes in a transaction of its own and holds the rows; the
    // transaction ends only once the request is blocked waiting for them. It commits, or rolls back when the test wants
    // the request to go on as if it had been alone.
    public static Task<HttpResponseMessage> LoseRaceAsync(
        this ApiFactory factory,
        Func<IServiceProvider, CancellationToken, Task> winner,
        Func<Task<HttpResponseMessage>> loser,
        bool winnerCommits = true) =>
        factory.WithScopeAsync(async services =>
        {
            var cancellationToken = TestContext.Current.CancellationToken;
            var db = services.GetRequiredService<OrderServiceDbContext>();

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await winner(services, cancellationToken);
            var winnerPid = await db.Database
                .SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"")
                .SingleAsync(cancellationToken);

            var losing = loser();
            await WaitUntilBlockedAsync(factory, winnerPid, losing, cancellationToken);
            if (winnerCommits)
            {
                await transaction.CommitAsync(cancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            return await losing;
        });

    private static async Task WaitUntilBlockedAsync(ApiFactory factory, int winnerPid, Task losing, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        while (!losing.IsCompleted && await CountBlockedAsync(factory, winnerPid, timeout.Token) == 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
        }

        losing.IsCompleted.ShouldBeFalse("The request finished without waiting for the row held by the winner.");
    }

    private static Task<int> CountBlockedAsync(ApiFactory factory, int winnerPid, CancellationToken cancellationToken) =>
        factory.WithDbContextAsync(db => db.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE {winnerPid} = ANY(pg_blocking_pids(pid))")
            .SingleAsync(cancellationToken));
}
