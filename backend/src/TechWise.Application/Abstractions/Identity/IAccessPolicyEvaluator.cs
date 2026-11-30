using TechWise.Domain.Access;

namespace TechWise.Application.Abstractions.Identity;

public enum AccessDecisionOutcome
{
    Allowed,
    NotAuthenticated,
    Forbidden
}

/// <summary>Authorization outcome plus a safe explanation (never an internal detail).</summary>
public sealed record AccessDecision(AccessDecisionOutcome Outcome, string Reason)
{
    public static AccessDecision Allow() =>
        new(AccessDecisionOutcome.Allowed, "The current identity satisfies this operation's requirement.");

    public static AccessDecision RequireAuthentication() =>
        new(AccessDecisionOutcome.NotAuthenticated, "Authentication is required to perform this operation.");

    public static AccessDecision Deny() =>
        new(AccessDecisionOutcome.Forbidden, "The current identity does not hold a role required by this operation.");
}

/// <summary>
/// Server-side authorization boundary (BR-02, BR-17). It is evaluated per operation from backend
/// state only; client-supplied identity or roles are never trusted, and role membership never
/// proves ownership of a product asset (OD-02).
/// </summary>
public interface IAccessPolicyEvaluator
{
    AccessDecision Evaluate(CurrentUserContext? user, AccessRequirement requirement);
}
