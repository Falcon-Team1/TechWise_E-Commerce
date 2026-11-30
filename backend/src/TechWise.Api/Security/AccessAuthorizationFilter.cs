using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using TechWise.Api.ErrorHandling;
using TechWise.Application.Abstractions.Identity;

namespace TechWise.Api.Security;

/// <summary>
/// Enforces <see cref="RequireAccessAttribute"/> on the server for every decorated operation.
/// It fails closed and produces the same problem+json contract as the rest of the API: an
/// anonymous identity receives 401, an identity without a required role receives 403.
/// <para>
/// No authentication scheme is registered in this phase (UD-02 pending), so this boundary must
/// never depend on framework challenge behaviour.
/// </para>
/// </summary>
public sealed class AccessAuthorizationFilter(
    ICurrentUserAccessor currentUser,
    IAccessPolicyEvaluator evaluator) : IAsyncAuthorizationFilter
{
    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var attribute = FindRequirement(context);

        if (attribute is null)
        {
            return Task.CompletedTask;
        }

        var decision = evaluator.Evaluate(currentUser.GetCurrentUser(), attribute.Requirement);

        if (decision.Outcome == AccessDecisionOutcome.Allowed)
        {
            return Task.CompletedTask;
        }

        var statusCode = decision.Outcome == AccessDecisionOutcome.NotAuthenticated
            ? StatusCodes.Status401Unauthorized
            : StatusCodes.Status403Forbidden;

        var problem = ApiProblemFactory.Create(context.HttpContext, statusCode, detail: decision.Reason);

        context.Result = new ObjectResult(problem)
        {
            StatusCode = statusCode,
            ContentTypes = { "application/problem+json" }
        };

        return Task.CompletedTask;
    }

    private static RequireAccessAttribute? FindRequirement(AuthorizationFilterContext context)
    {
        var fromEndpointMetadata = context.ActionDescriptor.EndpointMetadata
            .OfType<RequireAccessAttribute>()
            .LastOrDefault();

        if (fromEndpointMetadata is not null)
        {
            return fromEndpointMetadata;
        }

        if (context.ActionDescriptor is ControllerActionDescriptor descriptor)
        {
            return descriptor.MethodInfo.GetCustomAttribute<RequireAccessAttribute>(inherit: true)
                ?? descriptor.ControllerTypeInfo.GetCustomAttribute<RequireAccessAttribute>(inherit: true);
        }

        return null;
    }
}
