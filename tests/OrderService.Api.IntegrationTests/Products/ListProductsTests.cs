using System.Net;
using System.Net.Http.Json;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Products.Queries.ListProducts;

namespace OrderService.Api.IntegrationTests.Products;

// Other tests add products to the same database, so each test looks only at the products it created.
[Collection(ApiCollectionDefinition.Name)]
public sealed class ListProductsTests(ApiFactory factory)
{
    [Fact]
    public async Task Get_WithToken_ReturnsPriceCurrencyAndStock()
    {
        var keyboard = await factory.CreateProductAsync(price: 349.90m, stock: 7, currency: "USD", name: "Keyboard");
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/products", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var products = await ReadProductsAsync(response);
        products.ShouldContain(new ProductDto(keyboard.Id, "Keyboard", 349.90m, "USD", 7));
    }

    [Fact]
    public async Task Get_WithToken_ReturnsProductsOrderedByName()
    {
        var mouse = await factory.CreateProductAsync(name: $"Mouse {Guid.CreateVersion7()}");
        var keyboard = await factory.CreateProductAsync(name: $"Keyboard {Guid.CreateVersion7()}");
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/products", TestContext.Current.CancellationToken);

        var products = await ReadProductsAsync(response);
        products.Select(product => product.Id).Where(id => id == mouse.Id || id == keyboard.Id).ShouldBe([keyboard.Id, mouse.Id]);
    }

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorized()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/products", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<IReadOnlyList<ProductDto>> ReadProductsAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<IReadOnlyList<ProductDto>>(ApiJson.Options, TestContext.Current.CancellationToken)).ShouldNotBeNull();
}
