namespace TechWise.Application.Validation;

/// <summary>
/// One field-level validation failure. <c>Code</c> is stable and machine-readable;
/// <c>Message</c> is safe to show to a client.
/// </summary>
public sealed record ValidationFailure(string Field, string Code, string Message);

/// <summary>
/// Outcome of explicit request validation. Expected input errors are returned, not thrown, so the
/// API layer alone decides the RFC 7807 shape.
/// </summary>
public sealed class ValidationResult
{
    public static ValidationResult Success { get; } = new(Array.Empty<ValidationFailure>());

    private ValidationResult(IReadOnlyList<ValidationFailure> failures) => Failures = failures;

    public IReadOnlyList<ValidationFailure> Failures { get; }

    public bool IsValid => Failures.Count == 0;

    public static ValidationResult Invalid(params ValidationFailure[] failures) =>
        failures.Length == 0 ? Success : new(failures);

    public static ValidationResult Invalid(IEnumerable<ValidationFailure> failures)
    {
        ArgumentNullException.ThrowIfNull(failures);

        var materialized = failures.ToArray();
        return materialized.Length == 0 ? Success : new(materialized);
    }

    /// <summary>Groups messages by field for <c>ValidationProblemDetails.errors</c>.</summary>
    public IReadOnlyDictionary<string, string[]> ToErrorDictionary() =>
        Failures
            .GroupBy(failure => failure.Field, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(failure => failure.Message)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.Ordinal);
}
