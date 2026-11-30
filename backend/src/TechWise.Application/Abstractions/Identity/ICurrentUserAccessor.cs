namespace TechWise.Application.Abstractions.Identity;

/// <summary>
/// Minimal authenticated-principal shape. <see cref="UserId"/> is a string so the physical
/// database key type remains an open decision until Phase 3.
/// </summary>
public sealed record CurrentUserContext(
    string UserId,
    string? DisplayName,
    IReadOnlyCollection<string> Roles);

/// <summary>
/// Request-scoped access to the authenticated user.
/// <para>
/// The authentication provider is an open decision (UD-02). This foundation registers an
/// anonymous implementation; the real provider is wired in Phase 4 without changing
/// application services that depend on this boundary.
/// </para>
/// <para>
/// Authorization is always enforced by the backend (BR-17). Frontend visibility is not a
/// security control.
/// </para>
/// </summary>
public interface ICurrentUserAccessor
{
    /// <summary>Returns the current user, or <c>null</c> when the request is anonymous.</summary>
    CurrentUserContext? GetCurrentUser();
}
