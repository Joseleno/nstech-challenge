using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using OrderService.Application.Orders.Queries.GetOrderById;

namespace OrderService.Api.IntegrationTests.Support;

internal static class OrderClientExtensions
{
    public static async Task<HttpResponseMessage> PlaceOrderAsync(this HttpClient client, object body, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(body) };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static bool IsReplay(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.SingleOrDefault() == "true";

    public static Task<HttpResponseMessage> ConfirmOrderAsync(this HttpClient client, Guid orderId) =>
        client.PostAsync($"/orders/{orderId}/confirm", content: null, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> CancelOrderAsync(this HttpClient client, Guid orderId) =>
        client.PostAsync($"/orders/{orderId}/cancel", content: null, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> GetOrderAsync(this HttpClient client, Guid orderId) =>
        client.GetAsync($"/orders/{orderId}", TestContext.Current.CancellationToken);

    public static async Task<OrderDto> ReadOrderAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<OrderDto>(ApiJson.Options, TestContext.Current.CancellationToken)).ShouldNotBeNull();

    // Every error the API answers is ProblemDetails (RFC 9457) with the status of the response and the trace id the logs
    // carry, so each test that reads an error checks that too.
    public static Task<ProblemDetails> ReadProblemAsync(this HttpResponseMessage response) =>
        ReadProblemAsync<ProblemDetails>(response);

    public static Task<ValidationProblemDetails> ReadValidationProblemAsync(this HttpResponseMessage response) =>
        ReadProblemAsync<ValidationProblemDetails>(response);

    private static async Task<TProblem> ReadProblemAsync<TProblem>(HttpResponseMessage response)
        where TProblem : ProblemDetails
    {
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        var problem = (await response.Content.ReadFromJsonAsync<TProblem>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        problem.Status.ShouldBe((int)response.StatusCode);
        problem.TraceId().ShouldNotBeNull().ShouldMatch("^[0-9a-f]{32}$");

        return problem;
    }

    public static Task<string> ReadBodyAsync(this HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
