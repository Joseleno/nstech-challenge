using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;

namespace OrderService.Api.IntegrationTests.OpenApi;

[Collection(ApiCollectionDefinition.Name)]
public sealed class OpenApiTests(ApiFactory factory) : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _enabled =
        factory.WithWebHostBuilder(builder => builder.UseSetting("OpenApi:Enabled", "true"));

    [Fact]
    public async Task GetDocument_WhenEnabled_DescribesEveryEndpointWithoutAToken()
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var paths = document.RootElement.GetProperty("paths").EnumerateObject().Select(path => path.Name);
        paths.ShouldBe(
            ["/auth/token", "/orders", "/orders/{id}", "/orders/{id}/confirm", "/orders/{id}/cancel", "/products"],
            ignoreOrder: true);
    }

    [Fact]
    public async Task GetDocument_WhenEnabled_DeclaresTheBearerScheme()
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var scheme = document.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        scheme.GetProperty("type").GetString().ShouldBe("http");
        scheme.GetProperty("scheme").GetString().ShouldBe("bearer");
    }

    [Theory]
    [InlineData("/orders", "post")]
    [InlineData("/orders", "get")]
    [InlineData("/orders/{id}", "get")]
    [InlineData("/orders/{id}/confirm", "post")]
    [InlineData("/orders/{id}/cancel", "post")]
    [InlineData("/products", "get")]
    public async Task GetDocument_WhenEnabled_AsksForTheTokenOnProtectedEndpoints(string path, string method)
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var operation = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);
        operation.GetProperty("security").EnumerateArray().ShouldHaveSingleItem().TryGetProperty("Bearer", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task GetDocument_WhenEnabled_LeavesTheTokenEndpointAnonymous()
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        document.RootElement.GetProperty("paths").GetProperty("/auth/token").GetProperty("post")
            .TryGetProperty("security", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task GetDocument_WhenEnabled_DescribesTheStatusAsText()
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var status = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("OrderStatus");
        status.GetProperty("enum").EnumerateArray().Select(value => value.GetString())
            .ShouldBe(["Draft", "Placed", "Confirmed", "Canceled"]);
    }

    [Fact]
    public async Task GetDocument_WhenEnabled_DescribesTheQuantityAsAnIntegerOnly()
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var quantity = document.RootElement.GetProperty("components").GetProperty("schemas")
            .GetProperty("PlaceOrderItemRequest").GetProperty("properties").GetProperty("quantity");
        quantity.GetProperty("type").ToString().ShouldBe("integer");
    }

    [Theory]
    [InlineData("/auth/token")]
    [InlineData("/orders")]
    public async Task GetDocument_WhenEnabled_MarksTheRequestBodyAsRequired(string path)
    {
        using var client = _enabled.CreateClient();

        using var document = await ReadDocumentAsync(client);

        var requestBody = document.RootElement.GetProperty("paths").GetProperty(path).GetProperty("post").GetProperty("requestBody");
        requestBody.GetProperty("required").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task GetSwaggerUi_WhenEnabled_IsServedWithoutAToken()
    {
        using var client = _enabled.CreateClient();

        using var response = await client.GetAsync("/swagger/index.html", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("text/html");
    }

    [Fact]
    public async Task GetDocument_WhenDisabled_IsNotFound()
    {
        using var client = factory.CreateAuthenticatedClient(Roles.Admin);

        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    public async ValueTask DisposeAsync() => await _enabled.DisposeAsync();

    private static async Task<JsonDocument> ReadDocumentAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
