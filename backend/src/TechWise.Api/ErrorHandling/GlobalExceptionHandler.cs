using Microsoft.AspNetCore.Diagnostics;

namespace TechWise.Api.ErrorHandling;

/// <summary>
/// Converts unhandled exceptions into a problem+json 500 without leaking stack traces in
/// non-development environments. The full exception is always logged server-side.
/// </summary>
public sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        logger.LogError(
            exception,
            "Unhandled exception while processing {Method} {Path}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        var problem = ApiProblemFactory.Create(
            httpContext,
            StatusCodes.Status500InternalServerError,
            detail: environment.IsDevelopment() ? exception.Message : null);

        httpContext.Response.StatusCode = problem.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken);

        return true;
    }
}
