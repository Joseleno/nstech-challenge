using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Abstractions;
using OrderService.Domain.Products;

namespace OrderService.Api.IntegrationTests.Persistence;

[Collection(ApiCollectionDefinition.Name)]
public sealed class ProductReaderTests(ApiFactory factory)
{
    [Fact]
    public async Task GetByIdsAsync_WithKnownAndUnknownIds_ReturnsOnlyKnownProducts()
    {
        var first = await factory.CreateProductAsync();
        var second = await factory.CreateProductAsync();
        await factory.CreateProductAsync();

        var products = await GetByIdsAsync([first.Id, second.Id, Guid.CreateVersion7()]);

        products.Select(product => product.Id).ShouldBe([first.Id, second.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task GetByIdsAsync_WithNoIds_ReturnsNoProducts()
    {
        var products = await GetByIdsAsync([]);

        products.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetByIdsAsync_WithRepeatedId_ReturnsTheProductOnce()
    {
        var product = await factory.CreateProductAsync();

        var products = await GetByIdsAsync([product.Id, product.Id]);

        products.ShouldHaveSingleItem().Id.ShouldBe(product.Id);
    }

    private Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyCollection<Guid> ids) =>
        factory.WithScopeAsync(services =>
            services.GetRequiredService<IProductReader>().GetByIdsAsync(ids, TestContext.Current.CancellationToken));
}
