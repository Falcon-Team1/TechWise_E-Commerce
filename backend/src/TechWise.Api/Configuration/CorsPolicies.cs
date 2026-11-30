namespace TechWise.Api.Configuration;

public static class CorsPolicies
{
    /// <summary>
    /// Development-safe CORS policy. Origins come from <c>Cors:AllowedOrigins</c>; an empty list
    /// denies all cross-origin browser access (deny-by-default).
    /// </summary>
    public const string Frontend = "TechWiseFrontend";
}
