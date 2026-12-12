using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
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
        token.Alg.ShouldBe(SecurityAlgorithms.HmacSha256);
        token.Subject.ShouldBe(subject);
        token.GetClaim("role").Value.ShouldBe(role);
        token.Issuer.ShouldBe(ApiFactory.JwtIssuer);
        token.Audiences.ShouldBe([ApiFactory.JwtAudience]);
        (token.ValidTo - token.IssuedAt).ShouldBe(TimeSpan.FromMinutes(60));
    }

    // RFC 6749 asks for no-store on every response that carries a token, so no cache keeps it.
    [Fact]
    public async Task PostToken_WithValidCredentials_ForbidsCachingTheToken()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/auth/token", new { username = "alice", password = "alice123" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    // The other tests build tokens with a helper; this one proves the API accepts the token it issues.
    [Fact]
    public async Task PostToken_ReturnedToken_IsAcceptedByTheApi()
    {
        using var client = factory.CreateClient();
        using var tokenResponse = await client.PostAsJsonAsync("/auth/token", new { username = "alice", password = "alice123" }, TestContext.Current.CancellationToken);
        var body = await tokenResponse.Content.ReadFromJsonAsync<TokenBody>(TestContext.Current.CancellationToken);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.ShouldNotBeNull().AccessToken);

        using var response = await client.GetAsync("/unknown-route", TestContext.Current.CancellationToken);

        // 404 and not 401: the token passed authentication and only the route is missing.
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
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
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull().Errors.ShouldContainKey("Password");
        problem.TraceId().ShouldNotBeNull().ShouldMatch("^[0-9a-f]{32}$");
    }

    // There is no implicit required rule on the request: the body binder is what keeps a null one out of the action.
    [Theory]
    [InlineData("")]
    [InlineData("null")]
    public async Task PostToken_WithEmptyOrNullBody_ReturnsBadRequest(string body)
    {
        using var client = factory.CreateClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/auth/token", content, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private sealed record TokenBody(string AccessToken, int ExpiresIn);
}
