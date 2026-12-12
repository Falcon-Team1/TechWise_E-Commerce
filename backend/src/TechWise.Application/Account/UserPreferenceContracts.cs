namespace TechWise.Application.Account;

/// <summary>
/// A saved browse-filter preset for one category. <see cref="Query"/> is the raw catalogue query
/// string (for example <c>brand=Lenovo&amp;attr=ram_gb:min:16</c>) and is re-applied to the URL
/// unchanged; it is never re-interpreted as prose.
/// </summary>
public sealed record FilterPreset(string CategoryCode, string Query);

/// <summary>
/// The signed-in user's preferences. Defaults are created on first read, so a client always gets a
/// complete document instead of a special "no preferences yet" state.
/// </summary>
public sealed record UserPreferencesView(
    string? DefaultCategoryCode,
    string? PreferredCurrencyCode,
    IReadOnlyList<FilterPreset> FilterPresets,
    bool OnboardingCompleted,
    string Theme,
    bool EmailNotificationsEnabled,
    string? Locale,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Partial update. A null property keeps the stored value. Filter presets are replaced wholesale
/// when supplied, which makes the client's write idempotent.
/// </summary>
public sealed record UpdateUserPreferencesRequest(
    string? DefaultCategoryCode = null,
    string? PreferredCurrencyCode = null,
    IReadOnlyList<FilterPreset>? FilterPresets = null,
    bool? OnboardingCompleted = null,
    string? Theme = null,
    bool? EmailNotificationsEnabled = null,
    string? Locale = null);

/// <summary>Outcome of a preference update, including field-level validation errors.</summary>
public sealed record UserPreferencesResult(
    UserPreferencesView? Preferences,
    IReadOnlyDictionary<string, string[]>? Errors = null,
    string? Message = null)
{
    public bool Success => Preferences is not null;
}

/// <summary>Runtime preferences backed by the reserved <c>UserPreferences</c> table.</summary>
public interface IUserPreferenceService
{
    Task<UserPreferencesView> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<UserPreferencesResult> UpdateAsync(
        Guid userId,
        UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken = default);
}
