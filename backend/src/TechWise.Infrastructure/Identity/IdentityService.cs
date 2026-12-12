using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Identity;
using TechWise.Application.Notifications;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Notifications;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Local credential authentication against the TechWise database.
/// <para>
/// Registration grants the confirmed <c>Customer</c> role only. Role membership never proves
/// ownership of a product asset (BR-17): ownership-sensitive operations perform a separate
/// derivation from the active ownership period.
/// </para>
/// <para>
/// Sessions are an access-token/refresh-token pair. Only the access token is sent on ordinary API
/// calls; the refresh token rotates on every use, is stored hashed, and is revoked on logout,
/// password reset, or detected reuse.
/// </para>
/// </summary>
public sealed class IdentityService(
    TechWiseDbContext context,
    JwtTokenService tokenService,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions,
    IAuditRecorder auditRecorder,
    TimeProvider timeProvider,
    ILogger<IdentityService> logger) : IIdentityService
{
    private const int MinimumPasswordLength = 8;
    private const int MaximumPasswordLength = 256;

    private readonly EmailOptions _email = emailOptions.Value;

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var email = (request.Email ?? string.Empty).Trim();
        var displayName = (request.DisplayName ?? string.Empty).Trim();

        if (!IsValidEmail(email))
        {
            errors["email"] = ["A valid email address is required."];
        }

        if (displayName.Length is < 2 or > 200)
        {
            errors["displayName"] = ["Display name must be between 2 and 200 characters."];
        }

        var passwordErrors = ValidatePassword(request.Password);

        if (passwordErrors.Count > 0)
        {
            errors["password"] = passwordErrors.ToArray();
        }

        if (errors.Count > 0)
        {
            return AuthResult.Invalid("One or more validation errors occurred.", errors);
        }

        var normalizedEmail = Normalize(email);
        var existing = await context.Users
            .AnyAsync(user => user.ContactEmail == normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (existing)
        {
            return AuthResult.Conflict("An account with this email address already exists.");
        }

        var customerRole = await EnsureRoleAsync(AccessRole.Customer, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();

        var user = new User
        {
            ContactEmail = normalizedEmail,
            DisplayName = displayName,
            PasswordHash = Pbkdf2PasswordHasher.Hash(request.Password!),
            AccountStatusCode = AccountStatusCodes.Active,
            CreatedAt = now
        };

        user.RoleAssignments.Add(new UserRoleAssignment
        {
            RoleId = customerRole.RoleId,
            AssignedAt = now
        });

        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Registered user {UserId}.", user.UserId);

        auditRecorder.Record(new AuditEvent(
            Action: "auth.register",
            TargetType: "User",
            TargetId: user.UserId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        var roles = new[] { customerRole.RoleCode };
        return AuthResult.Success(await IssueSessionAsync(user, roles, now, cancellationToken).ConfigureAwait(false));
    }

    public async Task<AuthResult> SignInAsync(SignInRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return AuthResult.Invalid(
                "Email and password are required.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["email"] = ["Email is required."],
                    ["password"] = ["Password is required."]
                });
        }

        var normalizedEmail = Normalize(request.Email);
        var user = await context.Users
            .Include(item => item.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .FirstOrDefaultAsync(item => item.ContactEmail == normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        // A single generic failure message: it never reveals whether the address exists.
        if (user is null || !Pbkdf2PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            auditRecorder.Record(new AuditEvent(
                Action: "auth.sign_in",
                TargetType: "User",
                TargetId: null,
                Outcome: "Failed",
                OccurredAtUtc: timeProvider.GetUtcNow()));

            return AuthResult.Unauthorized("The email address or password is incorrect.");
        }

        if (!string.Equals(user.AccountStatusCode, AccountStatusCodes.Active, StringComparison.Ordinal))
        {
            return AuthResult.Inactive("This account is not active. Contact an administrator.");
        }

        var now = timeProvider.GetUtcNow();
        user.LastSignInAt = now;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var roles = ActiveRoles(user);

        auditRecorder.Record(new AuditEvent(
            Action: "auth.sign_in",
            TargetType: "User",
            TargetId: user.UserId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        return AuthResult.Success(await IssueSessionAsync(user, roles, now, cancellationToken).ConfigureAwait(false));
    }

    public async Task<AuthUser?> FindAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await context.Users
            .AsNoTracking()
            .Include(item => item.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .FirstOrDefaultAsync(item => item.UserId == userId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return null;
        }

        return new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, ActiveRoles(user));
    }

    public async Task<AuthResult> RefreshAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return AuthResult.InvalidSession("The session is no longer valid. Sign in again.");
        }

        var hash = SecureToken.Hash(refreshToken);
        var stored = await context.RefreshTokens
            .Include(token => token.User)
                .ThenInclude(user => user!.RoleAssignments)
                    .ThenInclude(assignment => assignment.Role)
            .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return AuthResult.InvalidSession("The session is no longer valid. Sign in again.");
        }

        var now = timeProvider.GetUtcNow();

        if (stored.ConsumedAtUtc is not null)
        {
            // The same rotating token was presented twice. Treat the family as compromised: revoke
            // every live session for this account rather than trusting either holder.
            await RevokeAllActiveAsync(stored.UserId, now, cancellationToken).ConfigureAwait(false);

            auditRecorder.Record(new AuditEvent(
                Action: "auth.refresh_reuse_detected",
                TargetType: "RefreshToken",
                TargetId: stored.RefreshTokenId.ToString(),
                Outcome: "Denied",
                ActorUserId: stored.UserId.ToString(),
                OccurredAtUtc: now));

            return AuthResult.InvalidSession("The session is no longer valid. Sign in again.");
        }

        if (stored.RevokedAtUtc is not null || stored.ExpiresAtUtc <= now)
        {
            return AuthResult.InvalidSession("The session is no longer valid. Sign in again.");
        }

        var user = stored.User;

        if (user is null || !string.Equals(user.AccountStatusCode, AccountStatusCodes.Active, StringComparison.Ordinal))
        {
            return AuthResult.InvalidSession("The session is no longer valid. Sign in again.");
        }

        stored.ConsumedAtUtc = now;

        var replacement = CreateRefreshToken(user.UserId, now);
        stored.ReplacedByRefreshTokenId = replacement.Entity.RefreshTokenId;
        context.RefreshTokens.Add(replacement.Entity);

        var access = tokenService.Create(
            new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, ActiveRoles(user)));

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        auditRecorder.Record(new AuditEvent(
            Action: "auth.refresh",
            TargetType: "RefreshToken",
            TargetId: replacement.Entity.RefreshTokenId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        return AuthResult.Success(WithRefresh(access, replacement.Raw, replacement.Entity));
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = SecureToken.Hash(refreshToken);
            var stored = await context.RefreshTokens
                .FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken)
                .ConfigureAwait(false);

            // Only the owner may revoke a token; a foreign or unknown token does not reveal anything.
            if (stored is not null
                && stored.UserId == userId
                && stored.RevokedAtUtc is null
                && stored.ConsumedAtUtc is null)
            {
                stored.RevokedAtUtc = now;
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        auditRecorder.Record(new AuditEvent(
            Action: "auth.logout",
            TargetType: "User",
            TargetId: userId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: userId.ToString(),
            OccurredAtUtc: now));
    }

    public async Task RequestPasswordResetAsync(string? email, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedEmail = string.IsNullOrWhiteSpace(email) ? string.Empty : Normalize(email);

        // The caller always receives the same acknowledgement; account existence and delivery state
        // are never observable from this method.
        if (!IsValidEmail(normalizedEmail))
        {
            return;
        }

        var user = await context.Users
            .FirstOrDefaultAsync(
                item => item.ContactEmail == normalizedEmail
                    && item.AccountStatusCode == AccountStatusCodes.Active,
                cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            auditRecorder.Record(new AuditEvent(
                Action: "auth.password_reset_requested",
                TargetType: "User",
                TargetId: null,
                Outcome: "NoMatch",
                OccurredAtUtc: now));

            return;
        }

        // At most one live reset link per account: requesting again invalidates the previous one.
        var outstanding = await context.PasswordResetTokens
            .Where(token => token.UserId == user.UserId
                && token.ConsumedAtUtc == null
                && token.ExpiresAtUtc > now)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var token in outstanding)
        {
            token.ConsumedAtUtc = now;
        }

        var raw = SecureToken.CreateRaw();
        var lifetime = Math.Clamp(_email.PasswordResetLifetimeMinutes, 5, 240);

        context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.UserId,
            TokenHash = SecureToken.Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(lifetime)
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        auditRecorder.Record(new AuditEvent(
            Action: "auth.password_reset_requested",
            TargetType: "User",
            TargetId: user.UserId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        var url = _email.PasswordResetUrlTemplate.Replace(
            "{token}",
            Uri.EscapeDataString(raw),
            StringComparison.Ordinal);

        try
        {
            await emailSender.SendAsync(
                new EmailMessage(
                    user.ContactEmail,
                    "Reset your TechWise password",
                    $"""
                    Hello {user.DisplayName},

                    A password reset was requested for your TechWise account. Open the link below to
                    choose a new password. The link expires in {lifetime} minutes and works once.

                    {url}

                    If you did not request this, ignore this message. Your password has not changed.
                    """),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // Delivery problems must not turn into an account-existence oracle or a 500.
            logger.LogWarning(exception, "Password reset email delivery failed for user {UserId}.", user.UserId);
        }
    }

    public async Task<PasswordResetTokenStatus> ValidatePasswordResetAsync(
        string? token,
        CancellationToken cancellationToken = default)
    {
        var stored = await FindResetTokenAsync(token, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();

        if (stored is null || stored.ConsumedAtUtc is not null || stored.ExpiresAtUtc <= now)
        {
            return new PasswordResetTokenStatus(false, null);
        }

        return new PasswordResetTokenStatus(true, stored.ExpiresAtUtc);
    }

    public async Task<AuthResult> ResetPasswordAsync(
        string? token,
        string? newPassword,
        CancellationToken cancellationToken = default)
    {
        var passwordErrors = ValidatePassword(newPassword);

        if (passwordErrors.Count > 0)
        {
            return AuthResult.Invalid(
                "One or more validation errors occurred.",
                new Dictionary<string, string[]>(StringComparer.Ordinal)
                {
                    ["newPassword"] = passwordErrors.ToArray()
                });
        }

        var stored = await FindResetTokenAsync(token, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();

        if (stored is null || stored.ConsumedAtUtc is not null || stored.ExpiresAtUtc <= now)
        {
            return AuthResult.InvalidReset(
                "This password reset link is invalid or has expired. Request a new one.");
        }

        var user = await context.Users
            .FirstOrDefaultAsync(item => item.UserId == stored.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return AuthResult.InvalidReset(
                "This password reset link is invalid or has expired. Request a new one.");
        }

        user.PasswordHash = Pbkdf2PasswordHasher.Hash(newPassword!);
        stored.ConsumedAtUtc = now;

        // Every other outstanding link for this account is now void, and every refresh session is
        // revoked so a stolen token cannot survive the reset.
        var remainingLinks = await context.PasswordResetTokens
            .Where(item => item.UserId == user.UserId
                && item.PasswordResetTokenId != stored.PasswordResetTokenId
                && item.ConsumedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var link in remainingLinks)
        {
            link.ConsumedAtUtc = now;
        }

        await RevokeAllActiveAsync(user.UserId, now, cancellationToken).ConfigureAwait(false);

        auditRecorder.Record(new AuditEvent(
            Action: "auth.password_reset_completed",
            TargetType: "User",
            TargetId: user.UserId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        return AuthResult.Completed();
    }

    /// <summary>Issues the access token plus a fresh hashed refresh row and persists the row.</summary>
    private async Task<AuthToken> IssueSessionAsync(
        User user,
        IReadOnlyList<string> roles,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var access = tokenService.Create(
            new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, roles));

        var refresh = CreateRefreshToken(user.UserId, now);
        context.RefreshTokens.Add(refresh.Entity);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return WithRefresh(access, refresh.Raw, refresh.Entity);
    }

    private (string Raw, RefreshToken Entity) CreateRefreshToken(Guid userId, DateTimeOffset now)
    {
        var raw = SecureToken.CreateRaw();
        var lifetime = Math.Clamp(_email.RefreshTokenLifetimeDays, 1, 365);

        return (raw, new RefreshToken
        {
            UserId = userId,
            TokenHash = SecureToken.Hash(raw),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(lifetime)
        });
    }

    private static AuthToken WithRefresh(AuthToken access, string raw, RefreshToken entity) =>
        access with
        {
            RefreshToken = raw,
            RefreshTokenExpiresAtUtc = entity.ExpiresAtUtc
        };

    private async Task<PasswordResetToken?> FindResetTokenAsync(string? token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var hash = SecureToken.Hash(token);

        return await context.PasswordResetTokens
            .FirstOrDefaultAsync(item => item.TokenHash == hash, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task RevokeAllActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await context.RefreshTokens
            .Where(token => token.UserId == userId
                && token.RevokedAtUtc == null
                && token.ConsumedAtUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var token in active)
        {
            token.RevokedAtUtc = now;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string[] ActiveRoles(User user) =>
        user.RoleAssignments
            .Where(assignment => assignment.EndedAt is null && assignment.Role is not null)
            .Select(assignment => assignment.Role!.RoleCode)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static IReadOnlyList<string> ValidatePassword(string? password)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(password))
        {
            failures.Add("Password is required.");
            return failures;
        }

        if (password.Length < MinimumPasswordLength)
        {
            failures.Add($"Password must be at least {MinimumPasswordLength} characters.");
        }

        if (password.Length > MaximumPasswordLength)
        {
            failures.Add($"Password must be at most {MaximumPasswordLength} characters.");
        }

        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
        {
            failures.Add("Password must contain at least one letter and one digit.");
        }

        return failures;
    }

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320)
        {
            return false;
        }

        try
        {
            var address = new MailAddress(email);
            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string Normalize(string email) => email.Trim().ToLowerInvariant();

    private async Task<Role> EnsureRoleAsync(string roleCode, CancellationToken cancellationToken)
    {
        var role = await context.Roles
            .FirstOrDefaultAsync(item => item.RoleCode == roleCode, cancellationToken)
            .ConfigureAwait(false);

        if (role is not null)
        {
            return role;
        }

        // Reference data should be seeded by `--seed`; creating the confirmed role here keeps
        // registration working on a database that was migrated but not seeded.
        role = new Role
        {
            RoleCode = roleCode,
            DisplayName = roleCode,
            Description = $"Confirmed TechWise role: {roleCode}."
        };

        context.Roles.Add(role);
        return role;
    }
}
