using Microsoft.EntityFrameworkCore;
using Npgsql;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Domain.Common;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class ProductPersistenceTests(ApiFactory factory)
{
    [Fact]
    public async Task SaveChanges_WithNewProduct_PersistsAllValues()
    {
        var product = await CreateProductAsync(name: "Keyboard", unitPrice: 349.95m, availableQuantity: 7);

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
        var product = await CreateProductAsync(availableQuantity: 0);

        var exception = await Should.ThrowAsync<PostgresException>(() =>
            factory.WithDbContextAsync(db => db.Products
                .Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(p => p.AvailableQuantity, p => p.AvailableQuantity - 1),
                    TestContext.Current.CancellationToken)));

        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    private async Task<Product> CreateProductAsync(string name = "Keyboard", decimal unitPrice = 10m, int availableQuantity = 10)
    {
        var product = Product.Create(Guid.CreateVersion7(), name, new Money(unitPrice, Currency.From("BRL")), availableQuantity);

        await factory.WithDbContextAsync(db =>
        {
            db.Products.Add(product);
            return db.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        return product;
    }
}
