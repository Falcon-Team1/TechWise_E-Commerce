using System.Text.Json;
using TechWise.Application.Catalog;

namespace TechWise.Application.Abstractions.Ai;

/// <summary>
/// Integration boundary for the AI provider.
/// <para>
/// AI is an input to backend validation — never an authority
/// (implementation/06_AI_BOUNDARIES.md, BR-01). The provider is configured through
/// environment variables (AI_PROVIDER, AI_API_KEY, AI_MODEL, AI_BASE_URL, AI_TIMEOUT_SECONDS)
/// and never has secrets committed to source control.
/// </para>
/// </summary>
public interface IAiInterpretationService
{
    /// <summary>Provider label for diagnostics (for example, a model family name).</summary>
    string ProviderName { get; }

    /// <summary>Whether a provider is configured. Core journeys must work when this is false.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Suggests structured requirements from natural language text. Returns null when the provider
    /// is unavailable, times out, or produces invalid output. Callers must fall back to deterministic
    /// interpretation.
    /// </summary>
    Task<AiRequirementSuggestion?> SuggestRequirementsAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a natural-language explanation for a decision outcome. Returns null when unavailable.
    /// </summary>
    Task<string?> ExplainDecisionAsync(string context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Free-form completion used by explanation and interview-wording features. The caller owns the
    /// prompt and validates the response; a null result always means "use the deterministic path".
    /// </summary>
    Task<string?> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken cancellationToken = default);
}

/// <summary>A provider's interpretation proposal. It is only a suggestion: it is validated against the same
/// controlled vocabulary and numeric ranges the deterministic parser uses, and rejected wholesale if
/// any part is invalid.</summary>
public sealed record AiRequirementSuggestion(
    StructuredRequirements? Requirements,
    IReadOnlyList<string>? InterpretedTerms,
    double? Confidence,
    string? ProviderLabel);

/// <summary>Configuration for the AI provider, read from environment variables only.</summary>
public sealed record AiOptions
{
    public string? Provider { get; init; }
    public string? ApiKey { get; init; }
    public string? Model { get; init; }
    public string? BaseUrl { get; init; }
    public string? ApiVersion { get; init; }
    public int TimeoutSeconds { get; init; } = 10;

    /// <summary>Hard cap on provider prompt size. Longer input is rejected before any request leaves the server.</summary>
    public int MaxPromptChars { get; init; } = 4000;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Provider)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(Model);
}
