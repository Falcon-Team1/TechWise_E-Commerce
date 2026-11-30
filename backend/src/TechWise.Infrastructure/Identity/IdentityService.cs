using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Identity;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Local credential authentication against the TechWise database.
/// <para>
/// Registration grants the confirmed <c>Customer</c> role only. Role membership never proves
/// ownership of a product asset (BR-17): ownership-sensitive operations perform a separate
/// derivation from the active ownership period.
/// </para>
/// </summary>
public sealed class IdentityService(
    TechWiseDbContext context,
    JwtTokenService tokenService,
    IAuditRecorder auditRecorder,
    TimeProvider timeProvider,
    ILogger<IdentityService> logger) : IIdentityService
{
    private const int MinimumPasswordLength = 8;
    private const int MaximumPasswordLength = 256;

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
        return AuthResult.Success(tokenService.Create(new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, roles)));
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

        var roles = user.RoleAssignments
            .Where(assignment => assignment.EndedAt is null && assignment.Role is not null)
            .Select(assignment => assignment.Role!.RoleCode)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        auditRecorder.Record(new AuditEvent(
            Action: "auth.sign_in",
            TargetType: "User",
            TargetId: user.UserId.ToString(),
            Outcome: "Succeeded",
            ActorUserId: user.UserId.ToString(),
            OccurredAtUtc: now));

        return AuthResult.Success(tokenService.Create(new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, roles)));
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

        var roles = user.RoleAssignments
            .Where(assignment => assignment.EndedAt is null && assignment.Role is not null)
            .Select(assignment => assignment.Role!.RoleCode)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AuthUser(user.UserId, user.ContactEmail, user.DisplayName, roles);
    }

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
