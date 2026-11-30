using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TechWise.Application.Validation;

namespace TechWise.Api.Tests;

/// <summary>
/// Hosts the real API pipeline in-memory with a deterministic development origin.
/// </summary>
public class TechWiseApiFactory : WebApplicationFactory<Program>
{
    public const string AllowedOrigin = "http://localhost:5173";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting participates in host configuration before Program reads Cors:AllowedOrigins.
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);

        // Test-only controllers prove the global exception handler, the validation mapping, and the
        // access boundary. They are never part of the production host.
        builder.ConfigureServices(services =>
        {
            services
                .AddControllers()
                .AddApplicationPart(typeof(ThrowingController).Assembly);

            services.AddSingleton<IRequestValidator<ProbeRequest>, ProbeRequestValidator>();
        });
    }
}

[ApiController]
public sealed class ThrowingController : ControllerBase
{
    [HttpGet("/api/v1/__test/throw")]
    public IActionResult Throw() => throw new InvalidOperationException("Intentional test failure.");
}
