namespace TechWise.Application.Search;

/// <summary>
/// One searchable field in a catalogue category. A field is either a normalized attribute
/// (<see cref="AttributeCode"/> is set) or a raw recorded fact name from an imported source.
/// </summary>
public sealed record CatalogueField(
    string Name,
    string? AttributeCode,
    string Kind,
    string? Unit,
    string? Range,
    IReadOnlyList<string> Samples,
    IReadOnlyList<string>? Values = null,
    IReadOnlyList<string>? AllowedValues = null,
    string? FacetType = null,
    bool IsFilterable = true);

/// <summary>Compact, DB-derived description of everything the interpreter is allowed to reference.</summary>
public sealed record CatalogueCategory(
    string Code,
    string Name,
    int ProductCount,
    IReadOnlyList<CatalogueField> Fields,
    IReadOnlyList<string>? Aliases = null,
    IReadOnlyList<string>? Capabilities = null,
    IReadOnlyList<string>? Currencies = null);

public sealed record CatalogueSchema(
    IReadOnlyList<CatalogueCategory> Categories,
    IReadOnlyList<string> Brands);

/// <summary>
/// Outcome of one AI-assisted search attempt. A response is present only when the provider plan was
/// validated strictly and executed. Otherwise <see cref="FallbackReason"/> explains, for the UI,
/// why the deterministic parser handled the sentence instead.
/// </summary>
public sealed record AiSearchAttempt(SearchResponse? Response, string? FallbackReason)
{
    public static AiSearchAttempt Applied(SearchResponse response) => new(response, null);

    public static AiSearchAttempt Fallback(string reason) => new(null, reason);

    public static class Reasons
    {
        public const string NotConfigured = "no-provider-key";
        public const string EmptyQuery = "empty-query";
        public const string EmptySchema = "empty-schema";
        public const string Timeout = "provider-timeout";
        public const string ProviderError = "provider-error";
        public const string MalformedResponse = "malformed-response";
        public const string ValidatorRejected = "validator-rejected";
        public const string NoStructuralSignal = "no-structural-signal";
    }
}

/// <summary>
/// One criterion proposed by the provider. <see cref="Field"/> is a <see cref="CatalogueField.Name"/>
/// or an attribute code; the backend resolves it against the live schema before use.
/// </summary>
public sealed record AiSearchCriterion(
    string Field,
    string Operator,
    string? TextValue,
    decimal? Value,
    decimal? MaxValue,
    double Weight,
    string Reason);

/// <summary>
/// Provider proposal for a search. It is never trusted directly: every field, operator, brand and
/// category is validated against the live catalogue before the deterministic SQL query runs.
/// </summary>
public sealed record AiSearchIntent(
    string? Category,
    string? Brand,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyList<AiSearchCriterion> HardFilters,
    IReadOnlyList<AiSearchCriterion> SoftPreferences,
    IReadOnlyList<string> Keywords,
    string Summary,
    double? Confidence,
    string ProviderLabel);

public static class AiSearchExecutors
{
    /// <summary>The AI interpreted the request and the backend executed the validated plan in SQL.</summary>
    public const string AiGrounded = "ai-assisted+grounded-search";

    /// <summary>No AI plan was applied; the deterministic parser interpreted the request.</summary>
    public const string Deterministic = "deterministic-backend";

    /// <summary>
    /// The whole request was an exact product name / model number / SKU. The ordinary catalogue
    /// lookup answered it and no AI provider was called.
    /// </summary>
    public const string ExactMatch = "deterministic-backend+exact-match";
}

/// <summary>Provider-neutral intent interpreter used by AI-assisted search.</summary>
public interface IAiSearchInterpreter
{
    bool IsConfigured { get; }

    string ProviderName { get; }

    string ModelName { get; }

    Task<AiSearchIntent?> InterpretAsync(
        string text,
        CatalogueSchema schema,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// A validated search plan ready for deterministic execution. The provider never sees the database
/// and never receives a query result; only this plan is handed to the catalogue query.
/// </summary>
public sealed record ValidatedAiSearch(
    string? CategoryCode,
    string? Brand,
    decimal? MinPrice,
    decimal? MaxPrice,
    IReadOnlyList<AiSearchCriterion> HardFilters,
    IReadOnlyList<AiSearchCriterion> SoftPreferences,
    IReadOnlyList<string> Keywords,
    string Summary,
    double? Confidence,
    string ProviderLabel)
{
    /// <summary>
    /// True when the validated plan carries a signal that can change which products match. Keywords
    /// only add a small ranking bonus, so a keywords-only plan would return the whole catalogue and
    /// must not be reported as an AI-filtered result set.
    /// </summary>
    public bool HasStructuralSignal =>
        !string.IsNullOrWhiteSpace(CategoryCode)
        || !string.IsNullOrWhiteSpace(Brand)
        || MinPrice is not null
        || MaxPrice is not null
        || HardFilters.Count > 0
        || SoftPreferences.Count > 0;
}
