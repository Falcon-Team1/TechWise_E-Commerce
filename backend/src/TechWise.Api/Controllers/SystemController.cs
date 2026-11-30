using Microsoft.AspNetCore.Mvc;
using TechWise.Application.Diagnostics;

namespace TechWise.Api.Controllers;

/// <summary>
/// System diagnostics. These are the only endpoints introduced so far; they expose no business
/// data and mutate no state.
/// </summary>
[ApiController]
[Route("api/v1/system")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SystemController(SystemHealthService healthService) : ControllerBase
{
    /// <summary>Liveness: the API process is serving requests.</summary>
    [HttpGet("health")]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    public ActionResult<HealthResponse> GetHealth() => Ok(healthService.GetHealth());

    /// <summary>
    /// Readiness: the infrastructure required to serve business traffic is available. Returns 503
    /// while the DBMS (UD-01) or the authentication provider (UD-02) is unresolved.
    /// </summary>
    [HttpGet("readiness")]
    [ProducesResponseType<ReadinessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ReadinessResponse>(StatusCodes.Status503ServiceUnavailable)]
    public ActionResult<ReadinessResponse> GetReadiness()
    {
        var readiness = healthService.GetReadiness();

        return readiness.Status == "ready"
            ? Ok(readiness)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, readiness);
    }
}
