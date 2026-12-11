using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using OrderService.Api.IntegrationTests.Support;
using OrderService.Application.Auth;

namespace OrderService.Api.IntegrationTests.Auth;

[Collection(ApiCollectionDefinition.Name)]
public sealed class TokenEndpointTests(ApiFactory factory)
{
    [Theory]
    [InlineData("alice", "alice123", "01970000-0000-7000-8000-000000000101", Roles.Customer)]
    [InlineData("bob", "bob123", "01970000-0000-7000-8000-000000000102", Roles.Customer)]
    [InlineData("admin", "admin123", "01970000-0000-7000-8000-000000000901", Roles.Admin)]
    public async Task PostToken_WithDemoUserCredentials_ReturnsTokenForThatUser(string username, string password, string subject, string role)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/auth/token", new { username, password }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<TokenBody>(TestContext.Current.CancellationToken);
        body.ShouldNotBeNull();
        body.ExpiresIn.ShouldBe(3600);
        var token = new JsonWebToken(body.AccessToken);
        token.Subject.ShouldBe(subject);
        token.GetClaim("role").Value.ShouldBe(role);
        token.Issuer.ShouldBe(ApiFactory.JwtIssuer);
        token.Audiences.ShouldBe([ApiFactory.JwtAudience]);
        (token.ValidTo - token.IssuedAt).ShouldBe(TimeSpan.FromMinutes(60));
    }

    [Theory]
    [InlineData("alice", "wrong-password")]
    [InlineData("nobody", "alice123")]
    public async Task PostToken_WithInvalidCredentials_ReturnsUnauthorizedProblemDetails(string username, string password)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/auth/token", new { username, password }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull().Code().ShouldBe(AuthErrors.InvalidCredentials.Code);
    }

    [Fact]
    public async Task PostToken_WithoutPassword_ReturnsBadRequestProblemDetails()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/auth/token", new { username = "alice" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull().TraceId().ShouldNotBeNull().ShouldMatch("^[0-9a-f]{32}$");
    }

    private sealed record TokenBody(string AccessToken, int ExpiresIn);
}
