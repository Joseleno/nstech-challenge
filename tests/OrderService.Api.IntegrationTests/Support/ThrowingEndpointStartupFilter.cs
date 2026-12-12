using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace OrderService.Api.IntegrationTests.Support;

// Appended after the application's pipeline, so the failures go through its exception handler.
internal sealed class ThrowingEndpointStartupFilter : IStartupFilter
{
    public const string Path = "/test/throw";

    public const string ExceptionMessage = "Internal detail that must not reach the client";

    // Throws what Kestrel throws for a body over the size limit, which the test server does not enforce.
    public const string TooLargePath = "/test/too-large";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            next(app);
            app.Map(Path, branch => branch.Run(_ => throw new InvalidOperationException(ExceptionMessage)));
            app.Map(TooLargePath, branch => branch.Run(_ =>
                throw new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge)));
        };
}
