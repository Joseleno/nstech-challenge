using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;
using Serilog.Core;
using Serilog.Events;

namespace OrderService.Api.IntegrationTests.Logging;

[Collection(ApiCollectionDefinition.Name)]
public sealed class LoggingTests(ApiFactory factory)
{
    [Fact]
    public async Task Get_UnknownRoute_LogsRequestWithProblemDetailsTraceId()
    {
        var sink = new CollectingLogSink();
        await using var app = CreateApp(sink);
        using var client = app.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/unknown-route", TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        var requestLog = sink.Events.Single(e => ScalarOf(e, "RequestPath") is "/unknown-route");
        ScalarOf(requestLog, "RequestMethod").ShouldBe("GET");
        ScalarOf(requestLog, "StatusCode").ShouldBe(StatusCodes.Status404NotFound);
        requestLog.Properties.ShouldContainKey("Elapsed");
        requestLog.TraceId.ShouldNotBeNull().ToHexString().ShouldBe(problem.ShouldNotBeNull().TraceId());
    }

    [Fact]
    public async Task Get_EndpointThatThrows_LogsExceptionOnceWithProblemDetailsTraceId()
    {
        var sink = new CollectingLogSink();
        await using var app = CreateApp(sink, services => services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>());
        using var client = app.CreateAuthenticatedClient();

        using var response = await client.GetAsync(ThrowingEndpointStartupFilter.Path, TestContext.Current.CancellationToken);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);

        var errorLog = sink.Events.Single(e => e.Exception is InvalidOperationException);
        errorLog.Level.ShouldBe(LogEventLevel.Error);
        errorLog.TraceId.ShouldNotBeNull().ToHexString().ShouldBe(problem.ShouldNotBeNull().TraceId());
    }

    // A body over the limit is the client's error: logged, but not as an error that would raise an alert.
    [Fact]
    public async Task Get_EndpointThatRejectsTheBodyAsTooLarge_LogsTheRejectionAsInformation()
    {
        var sink = new CollectingLogSink();
        await using var app = CreateApp(sink, services => services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>());
        using var client = app.CreateAuthenticatedClient();

        using var response = await client.GetAsync(ThrowingEndpointStartupFilter.TooLargePath, TestContext.Current.CancellationToken);

        sink.Events.Single(e => e.Exception is BadHttpRequestException).Level.ShouldBe(LogEventLevel.Information);
    }

    private WebApplicationFactory<Program> CreateApp(CollectingLogSink sink, Action<IServiceCollection>? configureServices = null) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<ILogEventSink>(sink);
                configureServices?.Invoke(services);
            }));

    private static object? ScalarOf(LogEvent logEvent, string property) =>
        logEvent.Properties.TryGetValue(property, out var value) && value is ScalarValue scalar ? scalar.Value : null;
}
