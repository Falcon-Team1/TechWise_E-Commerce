using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Identity;
using TechWise.Domain.Access;

namespace TechWise.Api.Tests;

public sealed class AccessBoundaryTests
{
    private readonly RoleAccessPolicyEvaluator _evaluator = new();

    private static CurrentUserContext User(params string[] roles) =>
        new("user-1", "Test User", roles);

    [Fact]
    public void Anonymous_IsNotAuthenticated()
    {
        var decision = _evaluator.Evaluate(null, AccessRequirement.AnyRole(AccessRole.Customer));

        Assert.Equal(AccessDecisionOutcome.NotAuthenticated, decision.Outcome);
    }

    [Fact]
    public void MatchingRole_IsAllowed()
    {
        var decision = _evaluator.Evaluate(
            User(AccessRole.Customer),
            AccessRequirement.AnyRole(AccessRole.Customer));

        Assert.Equal(AccessDecisionOutcome.Allowed, decision.Outcome);
    }

    [Fact]
    public void MultipleRoles_AreHonoured()
    {
        var decision = _evaluator.Evaluate(
            User(AccessRole.Customer, AccessRole.Reviewer),
            AccessRequirement.AnyRole(AccessRole.Reviewer));

        Assert.Equal(AccessDecisionOutcome.Allowed, decision.Outcome);
    }

    [Fact]
    public void MissingRole_IsForbidden()
    {
        var decision = _evaluator.Evaluate(
            User(AccessRole.Customer),
            AccessRequirement.AnyRole(AccessRole.Administrator));

        Assert.Equal(AccessDecisionOutcome.Forbidden, decision.Outcome);
    }

    [Fact]
    public void AuthenticatedRequirement_AcceptsAnyAuthenticatedIdentity()
    {
        var decision = _evaluator.Evaluate(User(), AccessRequirement.Authenticated);

        Assert.Equal(AccessDecisionOutcome.Allowed, decision.Outcome);
    }

    [Fact]
    public void UnknownRole_CannotBeUsedInARequirement()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            AccessRequirement.AnyRole("SuperUser"));

        Assert.Contains("SuperUser", exception.Message);
    }

    [Fact]
    public void ConfirmedRoles_AreExactlyTheDocumentedSet()
    {
        Assert.Equal(
            ["Customer", "Seller", "Reviewer", "Administrator"],
            AccessRole.All);

        Assert.True(AccessRole.IsDefined(AccessRole.Seller));
        Assert.False(AccessRole.IsDefined("SuperUser"));
        Assert.False(AccessRole.IsDefined(null));
    }
}
