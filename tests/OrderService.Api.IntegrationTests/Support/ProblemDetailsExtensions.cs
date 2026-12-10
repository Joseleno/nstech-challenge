using Microsoft.AspNetCore.Mvc;

namespace OrderService.Api.IntegrationTests.Support;

internal static class ProblemDetailsExtensions
{
    public static string? TraceId(this ProblemDetails problem) =>
        problem.Extensions.TryGetValue("traceId", out var traceId) ? traceId?.ToString() : null;
}
