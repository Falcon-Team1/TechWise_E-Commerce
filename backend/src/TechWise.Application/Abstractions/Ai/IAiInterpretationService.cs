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

    /// <summary>Configured model id. It is not a secret and is shown with AI-assisted results.</summary>
    string ModelName => ProviderName;

    /// <summary>Whether a provider is configured. Core journeys must work when this is false.</summary>
    bool IsConfigured { get; }

    /// <summary>
    /// Free-form completion used by AI-assisted search, interview wording, recommendation and
    /// explanation features. The caller owns the prompt and validates the response; a null result
    /// always means "use the deterministic path".
    /// </summary>
    /// <param name="maxTokens">Output budget. Reasoning models also consume part of it.</param>
    /// <param name="temperature">Provider sampling temperature.</param>
    Task<string?> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default,
        int? maxTokens = null,
        double? temperature = null);
}

/// <summary>Configuration for the AI provider, read from environment variables only.</summary>
public sealed record AiOptions
{
    public string? Provider { get; init; }
    public string? ApiKey { get; init; }
    public string? Model { get; init; }
    public string? BaseUrl { get; init; }
    public string? ApiVersion { get; init; }
    public int TimeoutSeconds { get; init; } = 10;

    /// <summary>
    /// Hard cap on provider prompt size. The AI search prompt contains a compact catalogue schema,
    /// so the default is large enough for the real catalogue instead of silently rejecting it.
    /// Longer input is rejected before any request leaves the server.
    /// </summary>
    public int MaxPromptChars { get; init; } = 20_000;

    /// <summary>Maximum hidden reasoning tokens requested from OpenRouter reasoning models.</summary>
    public int ReasoningMaxTokens { get; init; } = 700;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Provider)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(Model);
}
