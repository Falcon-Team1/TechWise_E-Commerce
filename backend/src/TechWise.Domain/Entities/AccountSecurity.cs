namespace TechWise.Domain.Entities;

/// <summary>
/// RS-01 RefreshToken — a rotating, revocable credential that can mint new access tokens.
/// <para>
/// Only a SHA-256 hash of the token is stored. The raw value exists solely in the response that
/// issued it and in the client's storage, so a database read cannot be replayed as a session.
/// </para>
/// </summary>
public class RefreshToken
{
    public Guid RefreshTokenId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }

    /// <summary>Set when the token was exchanged for a new pair. A consumed token is never valid again.</summary>
    public DateTimeOffset? ConsumedAtUtc { get; set; }

    /// <summary>Set when the session was revoked explicitly (logout, password reset, theft detection).</summary>
    public DateTimeOffset? RevokedAtUtc { get; set; }

    /// <summary>The rotated token that replaced this one, when the exchange succeeded.</summary>
    public Guid? ReplacedByRefreshTokenId { get; set; }

    public User? User { get; set; }
}

/// <summary>
/// RS-02 PasswordResetToken — a single-use, expiring password-recovery token.
/// <para>
/// The raw token is delivered only through <c>IEmailSender</c>; the database keeps its hash. Redeeming
/// the token replaces the password hash and revokes every refresh session for the account.
/// </para>
/// </summary>
public class PasswordResetToken
{
    public Guid PasswordResetTokenId { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? ConsumedAtUtc { get; set; }

    public User? User { get; set; }
}
