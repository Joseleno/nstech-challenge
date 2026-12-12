using Microsoft.OpenApi;

namespace OrderService.Api.OpenApi;

internal static class OpenApiServiceCollectionExtensions
{
    public static IServiceCollection AddOrderServiceOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Order Service",
                    Version = "v1",
                    Description = "Orders with stock control. Get a token from POST /auth/token with alice / alice123, "
                        + "bob / bob123 or admin / admin123, then paste the accessToken in Authorize.",
                };

                return Task.CompletedTask;
            });
            options.AddDocumentTransformer<BearerSecurityTransformer>();
            options.AddOperationTransformer<BearerSecurityTransformer>();
        });
}
