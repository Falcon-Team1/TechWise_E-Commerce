using TechWise.Application.Abstractions.Ai;
using TechWise.Application.Search;
using AbstractionsAi = TechWise.Application.Abstractions.Ai;
using SearchAi = TechWise.Application.Search;

namespace TechWise.Infrastructure.Ai;

/// <summary>
/// Registers "AI unavailable" explicitly instead of pretending a provider exists.
/// Callers already handle <see cref="IsConfigured"/> being false: search interpretation stays
/// deterministic, and decision explanations come from the decision engine (implementation/06_AI_BOUNDARIES.md §7).
/// </summary>
public sealed class UnconfiguredAiInterpretationService : IAiInterpretationService, IAiRequirementInterpreter
{
    public string ProviderName => "Not configured";

    public bool IsConfigured => false;

    public Task<AbstractionsAi.AiRequirementSuggestion?> SuggestRequirementsAsync(
        string text,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<AbstractionsAi.AiRequirementSuggestion?>(null);

    Task<SearchAi.AiRequirementSuggestion?> IAiRequirementInterpreter.SuggestRequirementsAsync(
        string text,
        CancellationToken cancellationToken) =>
        Task.FromResult<SearchAi.AiRequirementSuggestion?>(null);

    public Task<string?> ExplainDecisionAsync(string context, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<string?> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);
}
