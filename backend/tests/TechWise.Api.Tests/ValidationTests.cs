using TechWise.Application.Validation;

namespace TechWise.Api.Tests;

public sealed class ValidationTests
{
    [Fact]
    public void Success_HasNoFailures()
    {
        Assert.True(ValidationResult.Success.IsValid);
        Assert.Empty(ValidationResult.Success.Failures);
        Assert.Empty(ValidationResult.Success.ToErrorDictionary());
    }

    [Fact]
    public void Invalid_WithNoFailures_IsSuccess()
    {
        Assert.True(ValidationResult.Invalid().IsValid);
        Assert.True(ValidationResult.Invalid(Array.Empty<ValidationFailure>()).IsValid);
    }

    [Fact]
    public void Errors_AreGroupedByField()
    {
        var result = ValidationResult.Invalid(
            new ValidationFailure("Name", "required", "Name is required."),
            new ValidationFailure("Name", "too_long", "Name is too long."),
            new ValidationFailure("Quantity", "out_of_range", "Quantity must be positive."));

        var errors = result.ToErrorDictionary();

        Assert.False(result.IsValid);
        Assert.Equal(3, result.Failures.Count);
        Assert.Equal(2, errors.Count);
        Assert.Equal(["Name is required.", "Name is too long."], errors["Name"]);
        Assert.Equal(["Quantity must be positive."], errors["Quantity"]);
    }

    [Fact]
    public void BusinessRuleSet_ReturnsOnlyViolations()
    {
        var violations = BusinessRuleSet.Evaluate(11, [new MaximumTenRule()]);

        var violation = Assert.Single(violations);
        Assert.Equal("probe.maximum", violation.RuleCode);

        Assert.Empty(BusinessRuleSet.Evaluate(10, [new MaximumTenRule()]));
    }

    private sealed class MaximumTenRule : IBusinessRule<int>
    {
        public BusinessRuleViolation? Evaluate(int context) =>
            context > 10 ? new BusinessRuleViolation("probe.maximum", "The value exceeds the maximum.") : null;
    }
}
