using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace TechWise.Api.ErrorHandling;

/// <summary>
/// Single place that shapes RFC 7807 problem responses. Every error the API emits carries a
/// stable <c>code</c> and a <c>traceId</c> so the frontend can show a useful message without
/// leaking internals.
/// </summary>
public static class ApiProblemFactory
{
    public const string TypePrefix = "urn:techwise:problem:";

    public static ProblemDetails Create(
        HttpContext context,
        int statusCode,
        string? detail = null,
        string? code = null,
        IDictionary<string, string[]>? errors = null)
    {
        var (title, defaultCode) = Describe(statusCode);
        var resolvedCode = code ?? defaultCode;

        ProblemDetails problem = errors is null
            ? new ProblemDetails()
            : new ValidationProblemDetails(errors);

        problem.Status = statusCode;
        problem.Title = title;
        problem.Type = TypePrefix + resolvedCode;
        problem.Instance = context.Request.Path;
        problem.Detail = detail;
        problem.Extensions["code"] = resolvedCode;
        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

        return problem;
    }

    public static (string Title, string Code) Describe(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => ("The request could not be processed.", "bad_request"),
        StatusCodes.Status401Unauthorized => ("Authentication is required.", "unauthorized"),
        StatusCodes.Status403Forbidden => ("You are not authorized to perform this action.", "forbidden"),
        StatusCodes.Status404NotFound => ("The requested resource was not found.", "not_found"),
        StatusCodes.Status405MethodNotAllowed => ("The HTTP method is not supported for this resource.", "method_not_allowed"),
        StatusCodes.Status409Conflict => ("The request conflicts with the current state of the resource.", "conflict"),
        StatusCodes.Status415UnsupportedMediaType => ("The request content type is not supported.", "unsupported_media_type"),
        StatusCodes.Status422UnprocessableEntity => ("The request is structurally valid but violates a business rule.", "business_rule_violated"),
        StatusCodes.Status429TooManyRequests => ("Too many requests. Try again later.", "rate_limited"),
        >= StatusCodes.Status500InternalServerError => ("An unexpected error occurred.", "internal_error"),
        _ => ("The request could not be completed.", "request_failed")
    };
}
