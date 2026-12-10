using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace OrderService.Api.IntegrationTests.Support;

// Appended after the application's pipeline, so the failure goes through its exception handler.
internal sealed class ThrowingEndpointStartupFilter : IStartupFilter
{
    public const string Path = "/test/throw";

    public const string ExceptionMessage = "Internal detail that must not reach the client";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            next(app);
            app.Map(Path, branch => branch.Run(_ => throw new InvalidOperationException(ExceptionMessage)));
        };
}
