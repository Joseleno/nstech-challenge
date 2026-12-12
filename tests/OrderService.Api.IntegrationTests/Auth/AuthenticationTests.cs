using System.Net;
using System.Net.Http.Headers;
using Microsoft.IdentityModel.Tokens;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;

namespace OrderService.Api.IntegrationTests.Auth;

[Collection(ApiCollectionDefinition.Name)]
public sealed class AuthenticationTests(ApiFactory factory)
{
    // Every route requires a token unless it is marked anonymous, so this one is protected
    // before and after the orders endpoints exist.
    private const string ProtectedPath = "/orders";

    private const string AnySubject = "01970000-0000-7000-8000-00000000abcd";

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorizedProblemDetails()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
    }

    // One minute is past the 30-second clock skew, but inside the 5-minute default that was replaced.
    [Fact]
    public async Task Get_WithTokenExpiredOneMinuteAgo_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));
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
    public async Task Get_WithTokenFromAnotherIssuer_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, issuer: "another-issuer");
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_WithTokenForAnotherAudience_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, audience: "another-audience");
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // Same key, another algorithm: only HS256 is accepted.
    [Fact]
    public async Task Get_WithTokenSignedWithHs384_ReturnsUnauthorized()
    {
        var token = TestTokens.Create(Guid.CreateVersion7(), Roles.Customer, algorithm: SecurityAlgorithms.HmacSha384);
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_WithUnsignedToken_ReturnsUnauthorized()
    {
        var token = TestTokens.CreateUnsigned(Guid.CreateVersion7(), Roles.Admin);
        using var client = CreateClientWithToken(token);

        using var response = await client.GetAsync(ProtectedPath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // Signed with the API's key: only a bug in issuing or a leaked key produces one, and it is refused all the same.
    [Theory]
    [InlineData(null, new[] { Roles.Customer })]
    [InlineData("not-a-guid", new[] { Roles.Customer })]
    [InlineData(AnySubject, new string[0])]
    [InlineData(AnySubject, new[] { Roles.Customer, Roles.Admin })]
    [InlineData(AnySubject, new[] { "manager" })]
    public async Task Get_WithTokenWithoutOneGuidSubjectAndOneKnownRole_ReturnsUnauthorized(string? subject, string[] roles)
    {
        using var client = CreateClientWithToken(TestTokens.CreateWithClaims(subject, roles));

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
