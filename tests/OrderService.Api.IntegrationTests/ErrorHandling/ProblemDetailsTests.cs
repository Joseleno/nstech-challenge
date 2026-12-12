using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OrderService.Api.IntegrationTests.Support;

namespace OrderService.Api.IntegrationTests.ErrorHandling;

[Collection(ApiCollectionDefinition.Name)]
public sealed class ProblemDetailsTests(ApiFactory factory)
{
    [Fact]
    public async Task Get_UnknownRoute_ReturnsNotFoundProblemDetailsWithTraceId()
    {
        using var client = factory.CreateAuthenticatedClient();

        using var response = await client.GetAsync("/unknown-route", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull();
        problem.Status.ShouldBe(StatusCodes.Status404NotFound);
        problem.TraceId().ShouldNotBeNull().ShouldMatch("^[0-9a-f]{32}$");
    }

    [Fact]
    public async Task Get_EndpointThatThrows_ReturnsInternalServerErrorProblemDetailsWithoutExceptionDetails()
    {
        await using var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>()));
        using var client = app.CreateAuthenticatedClient();

        using var response = await client.GetAsync(ThrowingEndpointStartupFilter.Path, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain(ThrowingEndpointStartupFilter.ExceptionMessage);
        body.ShouldNotContain(nameof(InvalidOperationException));
    }

    [Fact]
    public async Task Get_EndpointThatRejectsTheBodyAsTooLarge_ReturnsPayloadTooLargeProblemDetails()
    {
        await using var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, ThrowingEndpointStartupFilter>()));
        using var client = app.CreateAuthenticatedClient();

        using var response = await client.GetAsync(ThrowingEndpointStartupFilter.TooLargePath, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull().Status.ShouldBe(StatusCodes.Status413PayloadTooLarge);
    }
}
