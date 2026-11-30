namespace TechWise.Domain.Access;

/// <summary>
/// The four confirmed RBAC roles (implementation/03_API_SPECIFICATION.md §2, OD-02).
/// Role membership is not ownership: a Seller role does not prove ownership of any asset
/// (implementation/05_BACKEND_SPECIFICATION.md §3.1).
/// </summary>
public static class AccessRole
{
    public const string Customer = "Customer";
    public const string Seller = "Seller";
    public const string Reviewer = "Reviewer";
    public const string Administrator = "Administrator";

    public static IReadOnlyList<string> All { get; } =
    [
        Customer,
        Seller,
        Reviewer,
        Administrator
    ];

    /// <summary>
    /// Returns whether the value is one of the confirmed roles. Unknown role names are rejected so
    /// no implementation can invent a role that the project documentation does not define.
    /// </summary>
    public static bool IsDefined(string? role) =>
        role is not null && All.Contains(role.Trim(), StringComparer.Ordinal);
}
