using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;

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
}
