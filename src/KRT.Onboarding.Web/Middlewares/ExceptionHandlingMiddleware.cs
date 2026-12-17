using KRT.Onboarding.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace KRT.Onboarding.Web.Middlewares;

/// <summary>
/// Global handler for unexpected failures. Known business failures never reach it:
/// they are returned through the Result Pattern.
/// </summary>
internal sealed partial class ExceptionHandlingMiddleware(
    RequestDelegate next,
    IProblemDetailsService problemDetailsService,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DuplicateKeyException exception) when (!context.Response.HasStarted)
        {
            // Two concurrent requests passed the business validation; the unique index rejected the second one.
            LogDuplicateKey(logger, exception);
            await WriteProblemAsync(context, StatusCodes.Status409Conflict, "A record with the same unique data already exists.");
        }
        catch (Exception exception) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            LogUnhandledException(logger, exception, context.Request.Method, context.Request.Path);
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, "An unexpected error occurred.");
        }
    }

    private async Task WriteProblemAsync(HttpContext context, int statusCode, string detail)
    {
        context.Response.StatusCode = statusCode;

        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = statusCode, Detail = detail }
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unique constraint violation.")]
    private static partial void LogDuplicateKey(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception on {Method} {Path}.")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, string method, string path);
}
