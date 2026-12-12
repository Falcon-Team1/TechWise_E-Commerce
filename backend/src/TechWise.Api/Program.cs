using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using TechWise.Api.Configuration;
using TechWise.Api.ErrorHandling;
using TechWise.Api.Middleware;
using TechWise.Api.Security;
using TechWise.Api.Startup;
using TechWise.Application;
using TechWise.Application.Diagnostics;
using TechWise.Application.Identity;
using TechWise.Application.Persistence;
using TechWise.Infrastructure;

// Optional developer convenience: backend/.env supplies local environment variables (AI provider
// configuration, local connection strings). Real environment variables always win, and the file is
// ignored by source control.
TechWise.Api.Startup.DotEnv.LoadNearest(Directory.GetCurrentDirectory());

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- composition
var persistenceOptions = builder.Configuration
    .GetSection(PersistenceOptions.SectionName)
    .Get<PersistenceOptions>() ?? new PersistenceOptions();

var jwtOptions = builder.Configuration
    .GetSection(JwtOptions.SectionName)
    .Get<JwtOptions>() ?? new JwtOptions();

if (!jwtOptions.HasSigningKey)
{
    if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
    {
        // Development convenience only: an ephemeral key means tokens do not survive a restart.
        // No secret is written to disk or to logs.
        jwtOptions.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        builder.Logging.AddFilter("TechWise.Api.Startup", LogLevel.Warning);
    }
    else
    {
        throw new InvalidOperationException(
            "Jwt:SigningKey is required outside development. Supply it through user secrets or the Jwt__SigningKey environment variable.");
    }
}

var jwtErrors = jwtOptions.Validate();

if (jwtErrors.Count > 0)
{
    throw new InvalidOperationException(
        "Invalid JWT configuration:" + Environment.NewLine + string.Join(Environment.NewLine, jwtErrors));
}

builder.Services.AddApplication();

// Local evidence storage is a development-safe implementation behind a provider-neutral interface.
// The root and size limit are configuration-driven; a production deployment can replace the
// implementation with object storage without touching the marketplace service.
builder.Services.Configure<TechWise.Infrastructure.Evidence.EvidenceStorageOptions>(
    builder.Configuration.GetSection("Evidence"));

builder.Services.AddInfrastructure(
    persistenceOptions,
    jwtOptions,
    // Parameter logging is a development diagnostic only; it is never enabled outside Development.
    enableSensitiveDataLogging: builder.Environment.IsDevelopment(),
    configuration: builder.Configuration);

builder.Services.AddSingleton(new ServiceInfo(
    ServiceName: "TechWise.Api",
    Version: Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.3.0",
    Environment: builder.Environment.EnvironmentName,
    StartedAtUtc: DateTimeOffset.UtcNow));

// ------------------------------------------------------------- authentication
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey!)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                await WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized);
            },
            OnForbidden = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden)
        };
    });

builder.Services.AddAuthorization();

// The authentication limit is configuration-driven so a test host or a constrained deployment can
// adjust it without changing code. The default stays restrictive.
var authenticationPermitLimit = builder.Configuration.GetValue("RateLimiting:Authentication:PermitLimit", 20);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy(RateLimitPolicies.Authentication, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authenticationPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.OnRejected = async (context, cancellationToken) =>
    {
        await WriteProblemAsync(context.HttpContext, StatusCodes.Status429TooManyRequests);
        _ = cancellationToken;
    };
});

builder.Services
    .AddControllers(options =>
    {
        // Server-side access boundary for every [RequireAccess] operation (BR-02, BR-17).
        options.Filters.Add<AccessAuthorizationFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        // Model-binding failures use the same problem+json contract as every other error.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(entry => entry.Value?.Errors.Count > 0)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value!.Errors
                        .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                            ? "The value is invalid."
                            : error.ErrorMessage)
                        .ToArray());

            var problem = ApiProblemFactory.Create(
                context.HttpContext,
                StatusCodes.Status400BadRequest,
                detail: "One or more validation errors occurred.",
                code: ApiValidation.ValidationFailedCode,
                errors: errors);

            return new BadRequestObjectResult(problem)
            {
                ContentTypes = { "application/problem+json" }
            };
        };
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

// ----------------------------------------------------------------------- CORS
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()?
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Select(origin => origin.Trim().TrimEnd('/'))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray() ?? [];

if (allowedOrigins.Any(origin => origin.Contains('*')))
{
    // A wildcard would defeat the allow-list. CORS is an explicit contract, not a default.
    throw new InvalidOperationException(
        "Cors:AllowedOrigins must list explicit origins; wildcards are not allowed.");
}

if (allowedOrigins.Any(origin =>
    !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins must contain absolute http(s) origins such as http://localhost:5173.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicies.Frontend, policy =>
    {
        if (allowedOrigins.Length == 0)
        {
            // Deny-by-default when no development origin is configured.
            policy.SetIsOriginAllowed(_ => false);
            return;
        }

        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

// ------------------------------------------------------------------ pipeline
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;

    if (response.HasStarted)
    {
        return;
    }

    var problem = ApiProblemFactory.Create(
        statusCodeContext.HttpContext,
        response.StatusCode);

    await response.WriteAsJsonAsync(
        problem,
        options: null,
        contentType: "application/problem+json");
});
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseCors(CorsPolicies.Frontend);
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (app.Environment.IsProduction())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Explicit database lifecycle commands. Normal startup never migrates or seeds.
if (await DatabaseCommands.TryRunAsync(app.Services, args))
{
    return;
}

app.MapGet("/", (IHostEnvironment environment) => Results.Ok(new
{
    service = "TechWise.Api",
    phase = "Database and Persistence",
    health = "/api/v1/system/health",
    readiness = "/api/v1/system/readiness",
    catalog = "/api/v1/catalog/products",
    openApi = environment.IsDevelopment() ? "/openapi/v1.json" : null
}));

app.Run();

static async Task WriteProblemAsync(HttpContext context, int statusCode)
{
    if (context.Response.HasStarted)
    {
        return;
    }

    context.Response.StatusCode = statusCode;
    context.Response.ContentType = "application/problem+json";

    var problem = ApiProblemFactory.Create(context, statusCode);

    await context.Response.WriteAsJsonAsync(problem);
}

/// <summary>Exposed so integration tests can host the real pipeline.</summary>
public partial class Program;
