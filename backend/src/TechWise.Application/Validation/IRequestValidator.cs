namespace TechWise.Application.Validation;

/// <summary>
/// Structural request validation boundary. Feature rules are added with their feature; this phase
/// defines the contract only, so validation stays explicit and unit-testable.
/// </summary>
public interface IRequestValidator<in TRequest>
{
    ValidationResult Validate(TRequest request);
}
