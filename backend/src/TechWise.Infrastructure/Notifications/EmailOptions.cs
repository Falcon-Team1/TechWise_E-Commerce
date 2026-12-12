namespace TechWise.Infrastructure.Notifications;

/// <summary>
/// Email delivery configuration.
/// <para>
/// This milestone ships the <c>console</c> sender only: messages are written to a local development
/// outbox directory. No SMTP, SendGrid, or SES credential is read or configured. A production
/// sender can be registered by the host without changing <c>IdentityService</c>.
/// </para>
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "console";

    /// <summary>Directory where development messages are written as .eml files.</summary>
    public string? DevOutboxPath { get; set; }

    /// <summary>Public URL of the reset form. <c>{token}</c> is replaced with the raw token.</summary>
    public string PasswordResetUrlTemplate { get; set; } =
        "http://localhost:5173/reset-password?token={token}";

    /// <summary>How long a password-reset link stays valid.</summary>
    public int PasswordResetLifetimeMinutes { get; set; } = 30;

    /// <summary>How long a refresh session stays valid before the user must sign in again.</summary>
    public int RefreshTokenLifetimeDays { get; set; } = 30;
}
