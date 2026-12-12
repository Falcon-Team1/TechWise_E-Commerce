namespace TechWise.Api.Security;

/// <summary>
/// Baseline security headers for every API response. The API only serves JSON, so the content
/// security policy can stay maximally restrictive: it must never be framed, must not load
/// subresources, and must not submit forms. The browser frontend is a separate origin and
/// configures its own policy.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ContentSecurityPolicy =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
        headers["Content-Security-Policy"] = ContentSecurityPolicy;

        return next(context);
    }
}
