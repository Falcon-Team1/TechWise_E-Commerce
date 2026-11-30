namespace TechWise.Application.Admin;

public sealed record AdminUserView(
    Guid UserId,
    string Email,
    string DisplayName,
    string AccountStatusCode,
    IReadOnlyList<string> Roles);

public sealed record RoleChangeResult(
    AdminUserView? User,
    string? ErrorCode,
    string? Message);

/// <summary>
/// Minimal administrative role management. Administrator-only by controller policy. A user can never
/// grant themselves Administrator, and no endpoint accepts a caller-supplied actor identifier.
/// </summary>
public interface IUserAdministrationService
{
    Task<AdminUserView?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminUserView>> ListUsersAsync(int take, CancellationToken cancellationToken = default);

    Task<RoleChangeResult> GrantRoleAsync(Guid actorUserId, Guid targetUserId, string roleCode, CancellationToken cancellationToken = default);

    Task<RoleChangeResult> RevokeRoleAsync(Guid actorUserId, Guid targetUserId, string roleCode, CancellationToken cancellationToken = default);
}

public static class RoleChangeErrorCodes
{
    public const string UserNotFound = "user_not_found";
    public const string RoleNotFound = "role_not_found";
    public const string SelfEscalation = "self_escalation_refused";
    public const string AlreadyAssigned = "role_already_assigned";
    public const string NotAssigned = "role_not_assigned";
    public const string LastAdministrator = "last_administrator";
}
