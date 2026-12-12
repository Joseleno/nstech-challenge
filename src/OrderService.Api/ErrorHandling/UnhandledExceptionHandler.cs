using Microsoft.AspNetCore.Diagnostics;

namespace OrderService.Api.ErrorHandling;

// Since .NET 10 the exception handler middleware stops logging an exception that an
// IExceptionHandler handles, so logging it here is what keeps it in the logs.
internal sealed partial class UnhandledExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // Kestrel and the framework throw this one for a request they refuse, with the status that fits,
        // such as 413 for a body over the size limit: an error of the client, so it keeps that status
        // and stays out of the error logs.
        if (exception is BadHttpRequestException badRequest)
        {
            LogRejectedRequest(logger, exception, httpContext.Request.Method, httpContext.Request.Path, badRequest.StatusCode);
            httpContext.Response.StatusCode = badRequest.StatusCode;
        }
        else
        {
            LogUnhandledException(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }

        await problemDetailsService.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext });

        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception while processing {RequestMethod} {RequestPath}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string requestMethod, PathString requestPath);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rejected {RequestMethod} {RequestPath} with {StatusCode}")]
    private static partial void LogRejectedRequest(ILogger logger, Exception exception, string requestMethod, PathString requestPath, int statusCode);
}
