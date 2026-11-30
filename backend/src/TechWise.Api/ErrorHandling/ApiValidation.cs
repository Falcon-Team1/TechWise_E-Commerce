using Microsoft.AspNetCore.Mvc;
using TechWise.Application.Validation;

namespace TechWise.Api.ErrorHandling;

/// <summary>
/// Maps validation outcomes to the single RFC 7807 error contract. Structural request failures are
/// 400 with <c>validation_failed</c>; violated business rules are 422 with
/// <c>business_rule_violated</c>. Neither exposes internals.
/// </summary>
public static class ApiValidation
{
    public const string ValidationFailedCode = "validation_failed";
    public const string BusinessRuleViolatedCode = "business_rule_violated";

    /// <summary>400 problem document with one entry per invalid field.</summary>
    public static ObjectResult ValidationProblem(HttpContext context, ValidationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var problem = ApiProblemFactory.Create(
            context,
            StatusCodes.Status400BadRequest,
            detail: "One or more validation errors occurred.",
            code: ValidationFailedCode,
            errors: ToMutable(result.ToErrorDictionary()));

        return AsProblemJson(problem, StatusCodes.Status400BadRequest);
    }

    /// <summary>422 problem document with one entry per violated rule code.</summary>
    public static ObjectResult BusinessRuleProblem(
        HttpContext context,
        IReadOnlyCollection<BusinessRuleViolation> violations)
    {
        ArgumentNullException.ThrowIfNull(violations);

        var errors = violations
            .GroupBy(violation => violation.RuleCode, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(violation => violation.Message)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.Ordinal);

        var problem = ApiProblemFactory.Create(
            context,
            StatusCodes.Status422UnprocessableEntity,
            detail: "One or more business rules were violated.",
            code: BusinessRuleViolatedCode,
            errors: errors);

        return AsProblemJson(problem, StatusCodes.Status422UnprocessableEntity);
    }

    private static IDictionary<string, string[]> ToMutable(IReadOnlyDictionary<string, string[]> errors) =>
        errors.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static ObjectResult AsProblemJson(ProblemDetails problem, int statusCode) =>
        new(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };
}
