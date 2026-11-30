namespace TechWise.Application.Diagnostics;

/// <summary>
/// Static metadata about the running service. Registered by the API host.
/// </summary>
public sealed record ServiceInfo(
    string ServiceName,
    string Version,
    string Environment,
    DateTimeOffset StartedAtUtc);

/// <summary>
/// Liveness payload for <c>GET /api/v1/system/health</c>.
/// Mirrors <c>frontend/src/lib/api/contracts.ts</c> (SystemHealthResponse).
/// </summary>
public sealed record HealthResponse(
    string Status,
    string Service,
    string Version,
    string Environment,
    DateTimeOffset TimestampUtc,
    double UptimeSeconds,
    IReadOnlyList<HealthCheckItem> Checks);

/// <summary>
/// Infrastructure-readiness payload for <c>GET /api/v1/system/readiness</c>.
/// </summary>
public sealed record ReadinessResponse(
    string Status,
    string Service,
    DateTimeOffset TimestampUtc,
    IReadOnlyList<HealthCheckItem> Checks);

/// <summary>
/// One named check. Status vocabulary is deliberately small and diagnostic-only:
/// <c>ok</c>, <c>degraded</c>, <c>failed</c>, <c>not_configured</c>.
/// </summary>
public sealed record HealthCheckItem(string Name, string Status, string Detail);
