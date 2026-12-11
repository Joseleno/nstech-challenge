using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Domain.Common;
using OrderService.Domain.Products;
using OrderService.Infrastructure.Persistence;

namespace OrderService.Api.IntegrationTests.Persistence;

// The work runs an UPDATE that hits the database at once, as the stock changes will, so only the
// transaction can undo it.
[Collection(ApiCollectionDefinition.Name)]
public sealed class TransactionRunnerTests(ApiFactory factory)
{
    private static readonly Error Failure = new("Test.Failed", "Failed on purpose.", ErrorType.Rule);

    [Fact]
    public async Task ExecuteAsync_WhenWorkSucceeds_CommitsTheWork()
    {
        var product = await factory.CreateProductAsync(stock: 5);

        await RunAsync(async (db, ct) =>
        {
            await DecreaseStockAsync(db, product, ct);
            return Result.Success(true);
        });

        (await ReadStockAsync(product)).ShouldBe(4);
    }

    [Fact]
    public async Task ExecuteAsync_WhenWorkFails_RollsBackTheWork()
    {
        var product = await factory.CreateProductAsync(stock: 5);

        var result = await RunAsync(async (db, ct) =>
        {
            await DecreaseStockAsync(db, product, ct);
            return Result.Failure<bool>(Failure);
        });

        result.Error.ShouldBe(Failure);
        (await ReadStockAsync(product)).ShouldBe(5);
    }

    [Fact]
    public async Task ExecuteAsync_WhenWorkThrows_RollsBackTheWork()
    {
        var product = await factory.CreateProductAsync(stock: 5);

        await Should.ThrowAsync<InvalidOperationException>(() => RunAsync<bool>(async (db, ct) =>
        {
            await DecreaseStockAsync(db, product, ct);
            throw new InvalidOperationException("Failed on purpose.");
        }));

        (await ReadStockAsync(product)).ShouldBe(5);
    }

    // The repeated Id fails only at SaveChanges, after the UPDATE already ran: both must roll back together.
    [Fact]
    public async Task ExecuteAsync_WhenSaveChangesFails_RollsBackTheWork()
    {
        var product = await factory.CreateProductAsync(stock: 5);

        await Should.ThrowAsync<DbUpdateException>(() => RunAsync(async (db, ct) =>
        {
            await DecreaseStockAsync(db, product, ct);
            db.Products.Add(Product.Create(product.Id, "Same Id", product.UnitPrice, availableQuantity: 1));
            return Result.Success(true);
        }));

        (await ReadStockAsync(product)).ShouldBe(5);
    }

    [Fact]
    public async Task ExecuteAsync_AfterFailedWork_DoesNotSaveWhatTheFailedWorkAdded()
    {
        var product = Product.Create(Guid.CreateVersion7(), "Never saved", new Money(10m, Currency.From("BRL")), availableQuantity: 1);

        await factory.WithScopeAsync(async services =>
        {
            var db = services.GetRequiredService<OrderServiceDbContext>();
            var runner = services.GetRequiredService<ITransactionRunner>();

            await runner.ExecuteAsync(
                _ =>
                {
                    db.Products.Add(product);
                    return Task.FromResult(Result.Failure<bool>(Failure));
                },
                TestContext.Current.CancellationToken);

            return await runner.ExecuteAsync(_ => Task.FromResult(Result.Success(true)), TestContext.Current.CancellationToken);
        });

        (await factory.WithDbContextAsync(db => db.Products.AnyAsync(p => p.Id == product.Id, TestContext.Current.CancellationToken))).ShouldBeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_AfterWorkThrows_DoesNotSaveWhatTheWorkAdded()
    {
        var product = Product.Create(Guid.CreateVersion7(), "Never saved", new Money(10m, Currency.From("BRL")), availableQuantity: 1);

        await factory.WithScopeAsync(async services =>
        {
            var db = services.GetRequiredService<OrderServiceDbContext>();
            var runner = services.GetRequiredService<ITransactionRunner>();

            await Should.ThrowAsync<InvalidOperationException>(() => runner.ExecuteAsync<bool>(
                _ =>
                {
                    db.Products.Add(product);
                    throw new InvalidOperationException("Failed on purpose.");
                },
                TestContext.Current.CancellationToken));

            return await runner.ExecuteAsync(_ => Task.FromResult(Result.Success(true)), TestContext.Current.CancellationToken);
        });

        (await factory.WithDbContextAsync(db => db.Products.AnyAsync(p => p.Id == product.Id, TestContext.Current.CancellationToken))).ShouldBeFalse();
    }

    private Task<Result<T>> RunAsync<T>(Func<OrderServiceDbContext, CancellationToken, Task<Result<T>>> work) =>
        factory.WithScopeAsync(services =>
        {
            var db = services.GetRequiredService<OrderServiceDbContext>();
            return services.GetRequiredService<ITransactionRunner>().ExecuteAsync(ct => work(db, ct), TestContext.Current.CancellationToken);
        });

    private static Task<int> DecreaseStockAsync(OrderServiceDbContext db, Product product, CancellationToken cancellationToken) =>
        db.Products
            .Where(p => p.Id == product.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.AvailableQuantity, p => p.AvailableQuantity - 1), cancellationToken);

    private Task<int> ReadStockAsync(Product product) =>
        factory.WithDbContextAsync(db => db.Products
            .Where(p => p.Id == product.Id)
            .Select(p => p.AvailableQuantity)
            .SingleAsync(TestContext.Current.CancellationToken));
}
