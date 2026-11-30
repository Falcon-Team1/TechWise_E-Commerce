namespace TechWise.Application.Identity;

public sealed record RegisterRequest(string Email, string DisplayName, string Password);

public sealed record SignInRequest(string Email, string Password);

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
    AuthUser User);

public enum AuthFailureKind
{
    None = 0,
    ValidationFailed = 1,
    EmailAlreadyRegistered = 2,
    InvalidCredentials = 3,
    AccountNotActive = 4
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

    public static AuthResult Invalid(string message, IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(AuthFailureKind.ValidationFailed, null, message, errors);

    public static AuthResult Conflict(string message) =>
        new(AuthFailureKind.EmailAlreadyRegistered, null, message);

    public static AuthResult Unauthorized(string message) =>
        new(AuthFailureKind.InvalidCredentials, null, message);

    public static AuthResult Inactive(string message) =>
        new(AuthFailureKind.AccountNotActive, null, message);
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
}
