using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Abstractions.Persistence;

namespace TechWise.Application.Diagnostics;

/// <summary>
/// Builds liveness and readiness payloads from the registered infrastructure boundaries.
/// Contains no business logic and reads no business data.
/// </summary>
public sealed class SystemHealthService(
    ServiceInfo serviceInfo,
    IPersistenceReadinessProbe persistence,
    IIdentityReadinessProbe identity,
    IAiInterpretationService ai,
    TimeProvider timeProvider)
{
    public HealthResponse GetHealth()
    {
        var now = timeProvider.GetUtcNow();
        var uptime = Math.Max(0, (now - serviceInfo.StartedAtUtc).TotalSeconds);

        return new HealthResponse(
            Status: "ok",
            Service: serviceInfo.ServiceName,
            Version: serviceInfo.Version,
            Environment: serviceInfo.Environment,
            TimestampUtc: now,
            UptimeSeconds: Math.Round(uptime, 1),
            Checks: BuildChecks());
    }

    /// <summary>
    /// Readiness requires both persistence and identity to be configured, because the product
    /// cannot serve authenticated business traffic without either. Both decisions are pending
    /// (UD-01, UD-02), so readiness is honestly <c>not_ready</c>. Liveness remains <c>ok</c>.
    /// </summary>
    public ReadinessResponse GetReadiness()
    {
        var persistenceState = persistence.Check();
        var identityState = identity.Check();

        var isReady = persistenceState.IsConfigured && identityState.IsConfigured;

        return new ReadinessResponse(
            Status: isReady ? "ready" : "not_ready",
            Service: serviceInfo.ServiceName,
            TimestampUtc: timeProvider.GetUtcNow(),
            Checks:
            [
                new HealthCheckItem("api", "ok", "The API request pipeline is serving requests."),
                new HealthCheckItem(
                    "persistence",
                    persistenceState.IsConfigured ? "ok" : "not_configured",
                    persistenceState.Detail),
                new HealthCheckItem(
                    "identity",
                    identityState.IsConfigured ? "ok" : "not_configured",
                    identityState.Detail)
            ]);
    }

    private IReadOnlyList<HealthCheckItem> BuildChecks()
    {
        var persistenceState = persistence.Check();
        var identityState = identity.Check();

        return
        [
            new HealthCheckItem("api", "ok", "The API request pipeline is serving requests."),
            new HealthCheckItem(
                "persistence",
                persistenceState.IsConfigured ? "ok" : "not_configured",
                persistenceState.Detail),
            new HealthCheckItem(
                "identity",
                identityState.IsConfigured ? "ok" : "not_configured",
                identityState.Detail),
            new HealthCheckItem(
                "ai",
                ai.IsConfigured ? "ok" : "not_configured",
                ai.IsConfigured
                    ? $"{ai.ProviderName} is configured; AI output still requires backend validation."
                    : "AI provider selection is pending (UD-03 / OD-11). AI-dependent journeys must fall back to deterministic behaviour.")
        ];
    }
}
