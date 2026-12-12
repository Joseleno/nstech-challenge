using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderService.Api.IntegrationTests.Support;
using Serilog.Core;
using Serilog.Events;

namespace OrderService.Api.IntegrationTests.Auth;

[Collection(ApiCollectionDefinition.Name)]
public sealed class JwtConfigurationTests(ApiFactory factory)
{
    [Theory]
    [InlineData("")]
    [InlineData("shorter-than-32-bytes")]
    [InlineData("                                        ")]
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

    // The compose default is published with the repository, so anyone can sign tokens with it.
    [Fact]
    public async Task Startup_WithTheSigningKeyOfDockerCompose_LogsAWarningToReplaceIt()
    {
        var sink = new CollectingLogSink();
        await using var app = CreateApp(sink, ReadDockerComposeSigningKey());

        _ = app.Services;

        sink.Events.ShouldContain(e => e.Level == LogEventLevel.Warning && e.RenderMessage(null).Contains("JWT_KEY"));
    }

    [Fact]
    public async Task Startup_WithAnotherSigningKey_DoesNotWarnAboutTheSigningKey()
    {
        var sink = new CollectingLogSink();
        await using var app = CreateApp(sink, ApiFactory.JwtSigningKey);

        _ = app.Services;

        sink.Events.ShouldNotContain(e => e.RenderMessage(null).Contains("JWT_KEY"));
    }

    private WebApplicationFactory<Program> CreateApp(CollectingLogSink sink, string signingKey) =>
        factory.WithWebHostBuilder(builder => builder
            .UseSetting("Jwt:SigningKey", signingKey)
            .ConfigureServices(services => services.AddSingleton<ILogEventSink>(sink)));

    private static string ReadDockerComposeSigningKey()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "docker-compose.yml")))
        {
            directory = directory.Parent ?? throw new InvalidOperationException("docker-compose.yml was not found above the test output.");
        }

        var compose = File.ReadAllText(Path.Combine(directory.FullName, "docker-compose.yml"));
        var key = Regex.Match(compose, @"Jwt__SigningKey: \$\{JWT_KEY:-(?<key>[^}]+)\}").Groups["key"].Value;
        key.ShouldNotBeNullOrEmpty();
        return key;
    }
}
