using TechWise.Application.Abstractions.Ai;

namespace TechWise.Infrastructure.Ai;

/// <summary>
/// Registers "AI unavailable" explicitly instead of pretending a provider exists.
/// Callers already handle <see cref="IsConfigured"/> being false: search interpretation stays
/// deterministic, and decision explanations come from the decision engine (implementation/06_AI_BOUNDARIES.md §7).
/// </summary>
public sealed class UnconfiguredAiInterpretationService : IAiInterpretationService
{
    public string ProviderName => "Not configured";

    public bool IsConfigured => false;

    public Task<string?> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default,
        int? maxTokens = null,
        double? temperature = null) =>
        Task.FromResult<string?>(null);
}
