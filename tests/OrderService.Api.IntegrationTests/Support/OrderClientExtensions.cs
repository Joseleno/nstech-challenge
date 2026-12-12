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

    public static async Task<ProblemDetails> ReadProblemAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    public static async Task<ValidationProblemDetails> ReadValidationProblemAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken)).ShouldNotBeNull();

    public static Task<string> ReadBodyAsync(this HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
