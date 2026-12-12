namespace TechWise.Application.Identity;

public sealed record RegisterRequest(string Email, string DisplayName, string Password);

public sealed record SignInRequest(string Email, string Password);

/// <summary>Exchanges a rotating refresh token for a new access/refresh pair.</summary>
public sealed record RefreshTokenRequest(string RefreshToken);

/// <summary>
/// Revokes the refresh session presented by a signed-in client. The access token identifies the
/// owner; the refresh token identifies which session to revoke.
/// </summary>
public sealed record LogoutRequest(string? RefreshToken);

/// <summary>Requests a password-recovery email. The response never reveals whether the account exists.</summary>
public sealed record PasswordResetRequest(string Email);

/// <summary>Completes a password reset with the single-use token from the email and a new password.</summary>
public sealed record PasswordResetCompleteRequest(string Token, string NewPassword);

/// <summary>Checks a reset link without consuming it.</summary>
public sealed record PasswordResetTokenRequest(string Token);

/// <summary>State of a reset link, used to render the set-password form honestly.</summary>
public sealed record PasswordResetTokenStatus(bool IsValid, DateTimeOffset? ExpiresAtUtc);

/// <summary>Generic acknowledgement for a reset request. Always the same body.</summary>
public sealed record PasswordResetAccepted(string Status, string Message);

/// <summary>Authenticated principal returned to the client. Never carries a password hash.</summary>
public sealed record AuthUser(
    Guid UserId,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles);

public sealed record AuthToken(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAtUtc,
    AuthUser User,
    string? RefreshToken = null,
    DateTimeOffset? RefreshTokenExpiresAtUtc = null);

public enum AuthFailureKind
{
    None = 0,
    ValidationFailed = 1,
    EmailAlreadyRegistered = 2,
    InvalidCredentials = 3,
    AccountNotActive = 4,

    /// <summary>A refresh token is unknown, expired, consumed, or revoked. Mapped to a generic 401.</summary>
    InvalidSessionToken = 5,

    /// <summary>A reset token is unknown, expired, or already used. Deliberately indistinguishable.</summary>
    InvalidResetToken = 6
}

/// <summary>
/// Outcome of an authentication operation. Failures carry a safe message and, for validation, the
/// field-level failures the API maps to problem+json.
/// </summary>
public sealed record AuthResult(
    AuthFailureKind Failure,
    AuthToken? Token = null,
    string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public bool Succeeded => Failure == AuthFailureKind.None && Token is not null;

    public static AuthResult Success(AuthToken token) => new(AuthFailureKind.None, token);

    /// <summary>A successful operation that does not issue a session (for example a password reset).</summary>
    public static AuthResult Completed() => new(AuthFailureKind.None);

    public static AuthResult Invalid(string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(AuthFailureKind.ValidationFailed, null, message, errors);

    public static AuthResult Conflict(string message) =>
        new(AuthFailureKind.EmailAlreadyRegistered, null, message);

    public static AuthResult Unauthorized(string message) =>
        new(AuthFailureKind.InvalidCredentials, null, message);

    public static AuthResult Inactive(string message) =>
        new(AuthFailureKind.AccountNotActive, null, message);

    public static AuthResult InvalidSession(string message) =>
        new(AuthFailureKind.InvalidSessionToken, null, message);

    public static AuthResult InvalidReset(string message) =>
        new(AuthFailureKind.InvalidResetToken, null, message);
}

/// <summary>
/// Local credential authentication boundary. The protocol is JWT bearer; the storage is the
/// TechWise database. Authorization remains a separate, role-based concern (BR-17).
/// </summary>
public interface IIdentityService
{
    Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    Task<AuthResult> SignInAsync(SignInRequest request, CancellationToken cancellationToken = default);

    Task<AuthUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Rotates a refresh token. A consumed token is treated as theft and revokes the family.</summary>
    Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Revokes the presented refresh session (or every session when no token is supplied).</summary>
    Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a reset token and sends the email when the account exists. Never reveals existence and
    /// never fails because delivery failed: the request is acknowledged either way.
    /// </summary>
    Task RequestPasswordResetAsync(string? email, CancellationToken cancellationToken = default);

    Task<PasswordResetTokenStatus> ValidatePasswordResetAsync(string? token, CancellationToken cancellationToken = default);

    Task<AuthResult> ResetPasswordAsync(string? token, string? newPassword, CancellationToken cancellationToken = default);
}
