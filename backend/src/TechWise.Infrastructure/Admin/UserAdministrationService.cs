using Microsoft.EntityFrameworkCore;
using TechWise.Application.Admin;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Admin;

/// <summary>
/// Administrative role management. The caller's identity comes from the authenticated token, never
/// from the request body. Self-granting Administrator is refused, and the last active Administrator
/// cannot be removed, so the deployment cannot be locked out of its own administration.
/// </summary>
public sealed class UserAdministrationService(TechWiseDbContext context, TimeProvider timeProvider) : IUserAdministrationService
{
    public async Task<AdminUserView?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var normalised = email.Trim().ToLowerInvariant();

        var user = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.ContactEmail != null && item.ContactEmail.ToLower() == normalised, cancellationToken)
            .ConfigureAwait(false);

        return user is null ? null : await ToViewAsync(user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AdminUserView>> ListUsersAsync(int take, CancellationToken cancellationToken = default)
    {
        var size = Math.Clamp(take, 1, 200);

        var users = await context.Users
            .AsNoTracking()
            .OrderByDescending(item => item.CreatedAt)
            .Take(size)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var views = new List<AdminUserView>(users.Count);

        foreach (var user in users)
        {
            views.Add(await ToViewAsync(user, cancellationToken).ConfigureAwait(false));
        }

        return views;
    }

    public async Task<IReadOnlyList<AdminRoleChangeAuditEntry>> ListRoleChangesAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        var size = Math.Clamp(take, 1, 200);

        var records = await context.AuditRecords
            .AsNoTracking()
            .Where(record => record.Action == "admin.role.grant" || record.Action == "admin.role.revoke")
            .OrderByDescending(record => record.EventAt)
            .Take(size)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return records
            .Select(record => new AdminRoleChangeAuditEntry(
                record.Action,
                record.ActorUserId?.ToString(),
                record.TargetId ?? string.Empty,
                record.Outcome,
                record.EventAt,
                record.MetadataJson))
            .ToArray();
    }

    public async Task<RoleChangeResult> GrantRoleAsync(
        Guid actorUserId,
        Guid targetUserId,
        string roleCode,
        CancellationToken cancellationToken = default)
    {
        var role = await context.Roles
            .FirstOrDefaultAsync(item => item.RoleCode == roleCode, cancellationToken)
            .ConfigureAwait(false);

        if (role is null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.RoleNotFound, $"Role '{roleCode}' does not exist.");
        }

        if (role.RoleCode == AccessRole.Administrator && actorUserId == targetUserId)
        {
            return new RoleChangeResult(
                null,
                RoleChangeErrorCodes.SelfEscalation,
                "An administrator cannot grant the Administrator role to their own account.");
        }

        var user = await context.Users.FirstOrDefaultAsync(item => item.UserId == targetUserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.UserNotFound, "The user does not exist.");
        }

        var openAssignment = await context.UserRoleAssignments
            .FirstOrDefaultAsync(
                item => item.UserId == targetUserId && item.RoleId == role.RoleId && item.EndedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (openAssignment is not null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.AlreadyAssigned, "The user already holds this role.");
        }

        context.UserRoleAssignments.Add(new UserRoleAssignment
        {
            UserId = targetUserId,
            RoleId = role.RoleId,
            AssignedAt = timeProvider.GetUtcNow()
        });

        context.AuditRecords.Add(new AuditRecord
        {
            Action = "admin.role.grant",
            ActorUserId = actorUserId,
            TargetType = "User",
            TargetId = targetUserId.ToString(),
            Outcome = "Succeeded",
            EventAt = timeProvider.GetUtcNow(),
            MetadataJson = $"{{\"roleCode\":\"{role.RoleCode}\"}}"
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new RoleChangeResult(await ToViewAsync(user, cancellationToken).ConfigureAwait(false), null,
            $"Granted {role.RoleCode}.");
    }

    public async Task<RoleChangeResult> RevokeRoleAsync(
        Guid actorUserId,
        Guid targetUserId,
        string roleCode,
        CancellationToken cancellationToken = default)
    {
        var role = await context.Roles
            .FirstOrDefaultAsync(item => item.RoleCode == roleCode, cancellationToken)
            .ConfigureAwait(false);

        if (role is null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.RoleNotFound, $"Role '{roleCode}' does not exist.");
        }

        var user = await context.Users.FirstOrDefaultAsync(item => item.UserId == targetUserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.UserNotFound, "The user does not exist.");
        }

        var assignment = await context.UserRoleAssignments
            .FirstOrDefaultAsync(
                item => item.UserId == targetUserId && item.RoleId == role.RoleId && item.EndedAt == null,
                cancellationToken)
            .ConfigureAwait(false);

        if (assignment is null)
        {
            return new RoleChangeResult(null, RoleChangeErrorCodes.NotAssigned, "The user does not hold this role.");
        }

        if (role.RoleCode == AccessRole.Administrator)
        {
            var remaining = await context.UserRoleAssignments
                .CountAsync(
                    item => item.RoleId == role.RoleId && item.EndedAt == null && item.UserId != targetUserId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (remaining == 0)
            {
                return new RoleChangeResult(
                    null,
                    RoleChangeErrorCodes.LastAdministrator,
                    "The last Administrator cannot be removed.");
            }
        }

        // Role history is retained: the assignment is ended, never deleted.
        assignment.EndedAt = timeProvider.GetUtcNow();

        context.AuditRecords.Add(new AuditRecord
        {
            Action = "admin.role.revoke",
            ActorUserId = actorUserId,
            TargetType = "User",
            TargetId = targetUserId.ToString(),
            Outcome = "Succeeded",
            EventAt = timeProvider.GetUtcNow(),
            MetadataJson = $"{{\"roleCode\":\"{role.RoleCode}\"}}"
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new RoleChangeResult(await ToViewAsync(user, cancellationToken).ConfigureAwait(false), null,
            $"Revoked {role.RoleCode}.");
    }

    private async Task<AdminUserView> ToViewAsync(User user, CancellationToken cancellationToken)
    {
        var roles = await context.UserRoleAssignments
            .AsNoTracking()
            .Where(assignment => assignment.UserId == user.UserId && assignment.EndedAt == null)
            .Select(assignment => assignment.Role!.RoleCode)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AdminUserView(user.UserId, user.ContactEmail ?? string.Empty, user.DisplayName, user.AccountStatusCode, roles);
    }
}
