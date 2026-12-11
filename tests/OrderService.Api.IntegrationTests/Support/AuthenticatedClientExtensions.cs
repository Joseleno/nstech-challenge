using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using OrderService.Application.Auth;

namespace OrderService.Api.IntegrationTests.Support;

internal static class AuthenticatedClientExtensions
{
    public static HttpClient CreateAuthenticatedClient(this WebApplicationFactory<Program> factory, string role = Roles.Customer, Guid? subject = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(subject ?? Guid.CreateVersion7(), role));

        return client;
    }
}
