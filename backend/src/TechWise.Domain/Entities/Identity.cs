namespace TechWise.Domain.Entities;

/// <summary>RL-01 User — platform account. Never stores an owner reference or a role.</summary>
public class User
{
    public Guid UserId { get; set; } = Guid.CreateVersion7();
    public string ContactEmail { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// PBKDF2 hash produced by the local credential store. A user without a hash (for example a
    /// future federated identity) cannot sign in with a password. Raw passwords are never stored.
    /// </summary>
    public string? PasswordHash { get; set; }

    public string AccountStatusCode { get; set; } = AccountStatusCodes.Active;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSignInAt { get; set; }

    public ICollection<UserRoleAssignment> RoleAssignments { get; set; } = [];
    public ICollection<UserPreference> Preferences { get; set; } = [];
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = [];
}

/// <summary>RL-02 Role — the four confirmed RBAC roles.</summary>
public class Role
{
    public Guid RoleId { get; set; } = Guid.CreateVersion7();
    public string RoleCode { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<UserRoleAssignment> UserAssignments { get; set; } = [];
    public ICollection<RolePermissionAssignment> PermissionAssignments { get; set; } = [];
}

/// <summary>RL-03 Permission — granular operation permission.</summary>
public class Permission
{
    public Guid PermissionId { get; set; } = Guid.CreateVersion7();
    public string PermissionCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public ICollection<RolePermissionAssignment> RoleAssignments { get; set; } = [];
}

/// <summary>
/// RL-04 UserRoleAssignment — time-aware role grant. Role membership is not ownership
/// (implementation/05 §3.1).
/// </summary>
public class UserRoleAssignment
{
    public Guid UserRoleAssignmentId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }

    public User? User { get; set; }
    public Role? Role { get; set; }
}

/// <summary>RL-05 RolePermissionAssignment — time-aware permission grant.</summary>
public class RolePermissionAssignment
{
    public Guid RolePermissionAssignmentId { get; set; } = Guid.CreateVersion7();
    public Guid RoleId { get; set; }
    public Guid PermissionId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset? EndedAt { get; set; }

    public Role? Role { get; set; }
    public Permission? Permission { get; set; }
}

/// <summary>RL-06 UserPreference — optional, scoped user preference.</summary>
public class UserPreference
{
    public Guid UserPreferenceId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string PreferenceType { get; set; } = string.Empty;
    public string PreferenceScope { get; set; } = string.Empty;
    public string PreferenceValue { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }

    public User? User { get; set; }
}
