using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Account;

/// <summary>
/// Runtime preferences on the reserved <c>UserPreferences</c> table.
/// <para>
/// Each setting is one row of (<c>PreferenceType</c>, <c>PreferenceScope</c>, <c>PreferenceValue</c>).
/// Reading creates the documented defaults once, so the UI never has to invent a value. The service
/// validates category references against the live taxonomy and never accepts a free-form currency
/// string or an unbounded saved query.
/// </para>
/// </summary>
public sealed partial class UserPreferenceService(TechWiseDbContext context, TimeProvider timeProvider)
    : TechWise.Application.Account.IUserPreferenceService
{
    private const string DefaultCategoryType = "catalog.defaultCategory";
    private const string CurrencyType = "display.currency";
    private const string FilterPresetType = "catalog.filterPreset";
    private const string OnboardingType = "onboarding.completed";
    private const string ThemeType = "display.theme";
    private const string EmailType = "notifications.email";
    private const string LocaleType = "display.locale";
    private const string GlobalScope = "global";

    private const int MaximumPresets = 10;
    private const int MaximumPresetQueryLength = 1000;
    private const int MaximumLocaleLength = 24;

    [GeneratedRegex("^[A-Z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyPattern();

    [GeneratedRegex("^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8}){0,3}$", RegexOptions.CultureInvariant)]
    private static partial Regex LocalePattern();

    public async Task<TechWise.Application.Account.UserPreferencesView> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rows = await LoadAsync(userId, cancellationToken).ConfigureAwait(false);
        var changed = EnsureDefaults(userId, rows);

        if (changed)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ToView(rows);
    }

    public async Task<TechWise.Application.Account.UserPreferencesResult> UpdateAsync(
        Guid userId,
        TechWise.Application.Account.UpdateUserPreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var rows = await LoadAsync(userId, cancellationToken).ConfigureAwait(false);
        EnsureDefaults(userId, rows);

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var now = timeProvider.GetUtcNow();

        string? defaultCategory = null;

        if (request.DefaultCategoryCode is not null)
        {
            var value = request.DefaultCategoryCode.Trim();

            if (value.Length == 0)
            {
                Set(rows, DefaultCategoryType, GlobalScope, string.Empty, now);
            }
            else if (!await CategoryExistsAsync(value, cancellationToken).ConfigureAwait(false))
            {
                errors["defaultCategoryCode"] = [$"'{value}' is not a known category."];
            }
            else
            {
                defaultCategory = value;
                Set(rows, DefaultCategoryType, GlobalScope, value, now);
            }
        }

        string? currency = null;

        if (request.PreferredCurrencyCode is not null)
        {
            var value = request.PreferredCurrencyCode.Trim().ToUpperInvariant();

            if (value.Length == 0)
            {
                Set(rows, CurrencyType, GlobalScope, string.Empty, now);
            }
            else if (!CurrencyPattern().IsMatch(value))
            {
                errors["preferredCurrencyCode"] = ["Use a three-letter ISO 4217 currency code such as EGP."];
            }
            else
            {
                currency = value;
                Set(rows, CurrencyType, GlobalScope, value, now);
            }
        }

        if (request.FilterPresets is not null)
        {
            var presets = request.FilterPresets
                .Where(preset => preset is not null)
                .ToList();

            if (presets.Count > MaximumPresets)
            {
                errors["filterPresets"] = [$"Save at most {MaximumPresets} filter presets."];
            }
            else
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var validated = new List<TechWise.Application.Account.FilterPreset>();

                foreach (var preset in presets)
                {
                    var categoryCode = (preset.CategoryCode ?? string.Empty).Trim();
                    var query = (preset.Query ?? string.Empty).Trim();

                    if (categoryCode.Length == 0)
                    {
                        errors["filterPresets"] = ["Every preset needs a category."];
                        break;
                    }

                    if (!seen.Add(categoryCode))
                    {
                        errors["filterPresets"] = ["Each category can have only one saved preset."];
                        break;
                    }

                    if (query.Length == 0 || query.Length > MaximumPresetQueryLength)
                    {
                        errors["filterPresets"] = [$"A preset query must be between 1 and {MaximumPresetQueryLength} characters."];
                        break;
                    }

                    if (query.StartsWith('?') || query.StartsWith('#'))
                    {
                        errors["filterPresets"] = ["A preset query must not start with '?' or '#'."];
                        break;
                    }

                    if (!await CategoryExistsAsync(categoryCode, cancellationToken).ConfigureAwait(false))
                    {
                        errors["filterPresets"] = [$"'{categoryCode}' is not a known category."];
                        break;
                    }

                    validated.Add(new TechWise.Application.Account.FilterPreset(categoryCode, query));
                }

                if (!errors.ContainsKey("filterPresets"))
                {
                    var existing = rows
                        .Where(pair => string.Equals(pair.Value.PreferenceType, FilterPresetType, StringComparison.Ordinal))
                        .GroupBy(pair => pair.Value.PreferenceScope, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(group => group.Key, group => group.First().Value, StringComparer.OrdinalIgnoreCase);

                    var desired = validated.ToDictionary(preset => preset.CategoryCode, StringComparer.OrdinalIgnoreCase);

                    foreach (var (scope, row) in existing)
                    {
                        if (desired.ContainsKey(scope))
                        {
                            continue;
                        }

                        context.UserPreferences.Remove(row);
                        rows.Remove(Key(FilterPresetType, row.PreferenceScope));
                    }

                    foreach (var preset in desired.Values)
                    {
                        if (existing.TryGetValue(preset.CategoryCode, out var row))
                        {
                            row.PreferenceValue = preset.Query;
                            row.UpdatedAt = now;
                            continue;
                        }

                        var created = new UserPreference
                        {
                            UserId = userId,
                            PreferenceType = FilterPresetType,
                            PreferenceScope = preset.CategoryCode,
                            PreferenceValue = preset.Query,
                            UpdatedAt = now
                        };

                        rows[Key(FilterPresetType, preset.CategoryCode)] = created;
                        context.UserPreferences.Add(created);
                    }
                }
            }
        }

        if (request.OnboardingCompleted is { } onboarding)
        {
            Set(rows, OnboardingType, GlobalScope, onboarding ? "true" : "false", now);
        }

        if (request.Theme is not null)
        {
            var theme = request.Theme.Trim().ToLowerInvariant();

            if (theme is not ("light" or "dark" or "system"))
            {
                errors["theme"] = ["Choose 'light', 'dark', or 'system'."];
            }
            else
            {
                Set(rows, ThemeType, GlobalScope, theme, now);
            }
        }

        if (request.EmailNotificationsEnabled is { } email)
        {
            Set(rows, EmailType, GlobalScope, email ? "true" : "false", now);
        }

        if (request.Locale is not null)
        {
            var locale = request.Locale.Trim();

            if (locale.Length == 0)
            {
                Set(rows, LocaleType, GlobalScope, string.Empty, now);
            }
            else if (locale.Length > MaximumLocaleLength || !LocalePattern().IsMatch(locale))
            {
                errors["locale"] = ["Use a locale such as 'en-GB'."];
            }
            else
            {
                Set(rows, LocaleType, GlobalScope, locale, now);
            }
        }

        if (errors.Count > 0)
        {
            return new TechWise.Application.Account.UserPreferencesResult(null, errors, "One or more preferences are invalid.");
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The view is rebuilt from the tracked rows, so the response reflects exactly what was stored.
        return new TechWise.Application.Account.UserPreferencesResult(ToView(rows));
    }

    private async Task<Dictionary<string, UserPreference>> LoadAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var rows = await context.UserPreferences
            .Where(preference => preference.UserId == userId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ToDictionary(
            row => Key(row.PreferenceType, row.PreferenceScope),
            row => row,
            StringComparer.Ordinal);
    }

    private bool EnsureDefaults(Guid userId, Dictionary<string, UserPreference> rows)
    {
        var now = timeProvider.GetUtcNow();
        var changed = false;

        changed |= Ensure(userId, rows, DefaultCategoryType, string.Empty, now);
        changed |= Ensure(userId, rows, CurrencyType, string.Empty, now);
        changed |= Ensure(userId, rows, OnboardingType, "false", now);
        changed |= Ensure(userId, rows, ThemeType, "light", now);
        changed |= Ensure(userId, rows, EmailType, "false", now);
        changed |= Ensure(userId, rows, LocaleType, string.Empty, now);

        return changed;
    }

    private bool Ensure(
        Guid userId,
        Dictionary<string, UserPreference> rows,
        string type,
        string value,
        DateTimeOffset now)
    {
        var key = Key(type, GlobalScope);

        if (rows.ContainsKey(key))
        {
            return false;
        }

        var row = new UserPreference
        {
            UserId = userId,
            PreferenceType = type,
            PreferenceScope = GlobalScope,
            PreferenceValue = value,
            UpdatedAt = now
        };

        rows[key] = row;
        context.UserPreferences.Add(row);
        return true;
    }

    private static void Set(
        Dictionary<string, UserPreference> rows,
        string type,
        string scope,
        string value,
        DateTimeOffset now)
    {
        var key = Key(type, scope);

        if (rows.TryGetValue(key, out var row))
        {
            row.PreferenceValue = value;
            row.UpdatedAt = now;
            return;
        }

        rows[key] = new UserPreference
        {
            UserId = rows.Values.Select(item => item.UserId).FirstOrDefault(id => id != Guid.Empty),
            PreferenceType = type,
            PreferenceScope = scope,
            PreferenceValue = value,
            UpdatedAt = now
        };
    }

    private static string Key(string type, string scope) => $"{type}::{scope}";

    private async Task<bool> CategoryExistsAsync(string categoryCode, CancellationToken cancellationToken) =>
        await context.Categories
            .AsNoTracking()
            .AnyAsync(category => category.CategoryCode == categoryCode, cancellationToken)
            .ConfigureAwait(false);

    private static TechWise.Application.Account.UserPreferencesView ToView(Dictionary<string, UserPreference> rows)
    {
        string Value(string type) =>
            rows.TryGetValue(Key(type, GlobalScope), out var row) ? row.PreferenceValue : string.Empty;

        var presets = rows.Values
            .Where(row => string.Equals(row.PreferenceType, FilterPresetType, StringComparison.Ordinal))
            .OrderBy(row => row.PreferenceScope, StringComparer.OrdinalIgnoreCase)
            .Select(row => new TechWise.Application.Account.FilterPreset(row.PreferenceScope, row.PreferenceValue))
            .ToList();

        var updatedAt = rows.Values.Count == 0
            ? DateTimeOffset.UtcNow
            : rows.Values.Max(row => row.UpdatedAt);

        return new TechWise.Application.Account.UserPreferencesView(
            EmptyToNull(Value(DefaultCategoryType)),
            EmptyToNull(Value(CurrencyType)),
            presets,
            string.Equals(Value(OnboardingType), "true", StringComparison.OrdinalIgnoreCase),
            Value(ThemeType) is { Length: > 0 } theme ? theme : "light",
            string.Equals(Value(EmailType), "true", StringComparison.OrdinalIgnoreCase),
            EmptyToNull(Value(LocaleType)),
            updatedAt);
    }

    private static string? EmptyToNull(string value) => value.Length == 0 ? null : value;
}
