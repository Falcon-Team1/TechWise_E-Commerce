using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Security;
using TechWise.Application.Abstractions.Identity;
using TechWise.Application.Validation;
using TechWise.Domain.Access;

namespace TechWise.Api.Tests;

// ---------------------------------------------------------------- validation probes

public sealed record ProbeRequest(string? Name, int Quantity);

public sealed class ProbeRequestValidator : IRequestValidator<ProbeRequest>
{
    public ValidationResult Validate(ProbeRequest request)
    {
        var failures = new List<ValidationFailure>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            failures.Add(new ValidationFailure(nameof(ProbeRequest.Name), "required", "Name is required."));
        }

        if (request.Quantity <= 0)
        {
            failures.Add(new ValidationFailure(nameof(ProbeRequest.Quantity), "out_of_range", "Quantity must be greater than zero."));
        }

        return failures.Count == 0 ? ValidationResult.Success : ValidationResult.Invalid(failures);
    }
}

[ApiController]
[Route("api/v1/__test")]
public sealed class ValidationProbeController(IRequestValidator<ProbeRequest> validator) : ControllerBase
{
    [HttpPost("validate")]
    public ActionResult Validate([FromBody] ProbeRequest request)
    {
        var result = validator.Validate(request);

        return result.IsValid ? NoContent() : ApiValidation.ValidationProblem(HttpContext, result);
    }

    [HttpPost("business-rule")]
    public ActionResult BusinessRule([FromBody] ProbeRequest request)
    {
        // A synthetic rule that proves the 422 contract. No product rule is defined yet.
        if (request.Quantity > 10)
        {
            return ApiValidation.BusinessRuleProblem(
                HttpContext,
                [new BusinessRuleViolation("probe.quantity_limit", "Quantity exceeds the allowed limit.")]);
        }

        return NoContent();
    }
}

// ------------------------------------------------------------------- access probes

[ApiController]
[Route("api/v1/__test")]
public sealed class AccessProbeController : ControllerBase
{
    [HttpGet("public")]
    public IActionResult Public() => Ok(new { scope = "public" });

    [HttpGet("protected/customer")]
    [RequireAccess(AccessRole.Customer)]
    public IActionResult CustomerOnly() => Ok(new { scope = AccessRole.Customer });

    [HttpGet("protected/admin")]
    [RequireAccess(AccessRole.Administrator)]
    public IActionResult AdministratorOnly() => Ok(new { scope = AccessRole.Administrator });
}

// -------------------------------------------------------- test-only identity host

/// <summary>
/// Test-only identity accessor. It reads request headers so a test can act as an authenticated
/// identity without introducing an authentication provider. It is never registered by the
/// production host.
/// </summary>
public sealed class HeaderCurrentUserAccessor(IHttpContextAccessor accessor) : ICurrentUserAccessor
{
    public CurrentUserContext? GetCurrentUser()
    {
        var context = accessor.HttpContext;

        if (context is null)
        {
            return null;
        }

        var userId = context.Request.Headers["X-Test-User-Id"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        var roles = context.Request.Headers["X-Test-Roles"].FirstOrDefault()?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            ?? [];

        return new CurrentUserContext(userId, userId, roles);
    }
}

/// <summary>Hosts the real pipeline with the test-only identity accessor installed.</summary>
public sealed class AuthorizedTechWiseApiFactory : TechWiseApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureServices(services =>
        {
            services.AddHttpContextAccessor();
            services.RemoveAll<ICurrentUserAccessor>();
            services.AddSingleton<ICurrentUserAccessor, HeaderCurrentUserAccessor>();
        });
    }
}
