using System.Net;
using System.Net.Http.Headers;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;

namespace OrderService.Api.IntegrationTests.Auth;

[Collection(ApiCollectionDefinition.Name)]
public sealed class AuthenticationTests(ApiFactory factory)
{
    // Every route requires a token unless it is marked anonymous, so this one is protected
    // before and after the orders endpoints exist.
    private const string ProtectedPath = "/orders";

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorizedProblemDetails()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task Get_WithExpiredToken_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, expiresAt: DateTimeOffset.UtcNow.AddMinutes(-10));
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_WithTokenSignedWithAnotherKey_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, signingKey: "another-signing-key-that-the-api-does-not-know");
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_UnknownRouteWithValidToken_ReturnsNotFound()
    {
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/unknown-route", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private HttpClient CreateClientWithToken(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }
}
