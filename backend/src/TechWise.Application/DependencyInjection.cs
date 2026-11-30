using Microsoft.Extensions.DependencyInjection;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Diagnostics;
using TechWise.Application.Identity;

namespace TechWise.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers application-layer services. Business services are added per feature phase; this
    /// phase registers diagnostics plus the provider-neutral authorization evaluator.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SystemHealthService>();
        services.AddSingleton<IAccessPolicyEvaluator, RoleAccessPolicyEvaluator>();

        return services;
    }
}
