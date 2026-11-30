using TechWise.Application.Abstractions.Identity;

namespace TechWise.Infrastructure.Identity;

/// <summary>
/// Anonymous accessor for the pre-authentication foundation. Phase 4 replaces it with the
/// selected authentication provider (UD-02). No client-supplied identity is trusted.
/// </summary>
public sealed class AnonymousCurrentUserAccessor : ICurrentUserAccessor
{
    public CurrentUserContext? GetCurrentUser() => null;
}
