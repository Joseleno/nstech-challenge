using Microsoft.Extensions.Options;

namespace OrderService.Api.Auth;

// The demo starts with one command because its signing key is public; anywhere else, that key must be replaced.
internal sealed partial class DemonstrationKeyWarning(IOptions<JwtOptions> options, ILogger<DemonstrationKeyWarning> logger)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.Value.SigningKey == JwtOptions.DemonstrationSigningKey)
        {
            LogDemonstrationKey(logger);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Jwt:SigningKey is the public demonstration key of docker-compose.yml, so anyone can sign tokens with it. Set JWT_KEY to replace it.")]
    private static partial void LogDemonstrationKey(ILogger logger);
}
