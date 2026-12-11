using Microsoft.AspNetCore.Mvc;
using OrderService.Domain.Common;

namespace OrderService.Api.ErrorHandling;

internal static class ProblemResults
{
    public static ObjectResult ProblemFor(this ControllerBase controller, Error error) =>
        controller.Problem(
            detail: error.Message,
            statusCode: StatusCodeFor(error.Type),
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });

    // The only place where an error type becomes an HTTP status.
    private static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Rule => StatusCodes.Status422UnprocessableEntity,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown error type."),
    };
}
