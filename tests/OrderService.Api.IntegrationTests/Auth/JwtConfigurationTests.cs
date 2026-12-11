using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using OrderService.Api.IntegrationTests.Support;

namespace OrderService.Api.IntegrationTests.Auth;

[Collection(ApiCollectionDefinition.Name)]
public sealed class JwtConfigurationTests(ApiFactory factory)
{
    [Theory]
    [InlineData("")]
    [InlineData("shorter-than-32-bytes")]
    public async Task Startup_WithInvalidSigningKey_FailsToStart(string signingKey)
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.UseSetting("Jwt:SigningKey", signingKey));

        var exception = Should.Throw<OptionsValidationException>(() => app.Services);

        exception.Message.ShouldContain("Jwt:SigningKey");
    }

    [Theory]
    [InlineData("Jwt:Issuer")]
    [InlineData("Jwt:Audience")]
    public async Task Startup_WithoutIssuerOrAudience_FailsToStart(string setting)
    {
        await using var app = factory.WithWebHostBuilder(builder => builder.UseSetting(setting, ""));

        var exception = Should.Throw<OptionsValidationException>(() => app.Services);

        exception.Message.ShouldContain("Jwt:Issuer and Jwt:Audience are required.");
    }
}
