using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class ProductPersistenceTests(ApiFactory factory)
{
    [Fact]
    public async Task SaveChanges_WithNewProduct_PersistsAllValues()
    {
        var product = await factory.CreateProductAsync(price: 349.95m, stock: 7, name: "Keyboard");

        var loaded = await factory.WithDbContextAsync(db =>
            db.Products.AsNoTracking().SingleAsync(p => p.Id == product.Id, TestContext.Current.CancellationToken));

        loaded.Name.ShouldBe("Keyboard");
        loaded.UnitPrice.Amount.ShouldBe(349.95m);
        loaded.UnitPrice.Currency.Code.ShouldBe("BRL");
        loaded.AvailableQuantity.ShouldBe(7);
    }

    [Fact]
    public async Task ExecuteUpdate_TakingStockBelowZero_IsRejectedByDatabase()
    {
        var product = await factory.CreateProductAsync(stock: 0);

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            factory.WithDbContextAsync(db => db.Products
                .Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(p => p.AvailableQuantity, p => p.AvailableQuantity - 1),
                    TestContext.Current.CancellationToken)));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task GetByIdsAsync_WithKnownAndUnknownIds_ReturnsOnlyKnownProducts()
    {
        var first = await factory.CreateProductAsync();
        var second = await factory.CreateProductAsync();
        await factory.CreateProductAsync();

        var products = await factory.WithScopeAsync(services => services.GetRequiredService<IProductReader>()
            .GetByIdsAsync([first.Id, second.Id, Guid.CreateVersion7()], TestContext.Current.CancellationToken));

        products.Select(product => product.Id).ShouldBe([first.Id, second.Id], ignoreOrder: true);
    }
}
