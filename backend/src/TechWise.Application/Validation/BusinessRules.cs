namespace TechWise.Application.Validation;

/// <summary>
/// A violated business rule. <c>RuleCode</c> is stable and never a localized sentence.
/// </summary>
public sealed record BusinessRuleViolation(string RuleCode, string Message);

/// <summary>
/// One business rule. Returning <c>null</c> means the rule is satisfied.
/// <para>
/// A missing or unknown input must never be reported as satisfied (BR-12), so implementations
/// must treat unknown data explicitly rather than assuming the rule passed.
/// </para>
/// </summary>
public interface IBusinessRule<in TContext>
{
    BusinessRuleViolation? Evaluate(TContext context);
}

public static class BusinessRuleSet
{
    /// <summary>Evaluates every rule and returns only the violations, in rule order.</summary>
    public static IReadOnlyList<BusinessRuleViolation> Evaluate<TContext>(
        TContext context,
        IEnumerable<IBusinessRule<TContext>> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return rules
            .Select(rule => rule.Evaluate(context))
            .Where(violation => violation is not null)
            .Select(violation => violation!)
            .ToArray();
    }
}
