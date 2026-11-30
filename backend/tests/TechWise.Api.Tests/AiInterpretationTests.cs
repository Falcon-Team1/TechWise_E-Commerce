using TechWise.Application.Catalog;
using TechWise.Application.Search;

namespace TechWise.Api.Tests;

/// <summary>
/// The AI boundary must never be able to change search behaviour when it is absent, slow, broken, or
/// wrong. These tests drive the provider-neutral guard directly.
/// </summary>
public sealed class AiInterpretationTests
{
    private static readonly IReadOnlyCollection<string> Brands = ["Nexus", "Falcon", "Aurora"];

    private static RequirementInterpretation Deterministic() => new(
        RawText: "gaming laptop 16GB",
        Requirements: new StructuredRequirements { CategoryCode = "laptops", MinRamGb = 16 },
        InterpretedTerms: [new InterpretedTerm("laptop", "category: laptops")],
        MatchesNothing: false,
        AiInterpretationWouldHelp: false,
        Explanation: "Deterministic interpretation.");

    private static Task<AiInterpretationOutcome> RunAsync(IAiRequirementInterpreter? ai, TimeSpan? timeout = null) =>
        AiInterpretation.InterpretAsync(
            ai,
            "gaming laptop 16GB",
            _ => Task.FromResult(Deterministic()),
            Brands,
            timeout ?? TimeSpan.FromSeconds(1),
            CancellationToken.None,
            ["laptops", "smartphones", "headphones", "monitors", "washing_machines", "clothing"]);

    private sealed class FakeInterpreter(
        bool configured,
        Func<CancellationToken, Task<AiRequirementSuggestion?>>? suggest = null) : IAiRequirementInterpreter
    {
        public string ProviderName => "fake-provider";

        public bool IsConfigured => configured;

        public Task<AiRequirementSuggestion?> SuggestRequirementsAsync(string text, CancellationToken cancellationToken = default) =>
            suggest?.Invoke(cancellationToken) ?? Task.FromResult<AiRequirementSuggestion?>(null);
    }

    [Fact]
    public async Task Unconfigured_provider_uses_the_deterministic_interpreter()
    {
        var outcome = await RunAsync(new FakeInterpreter(false));

        Assert.False(outcome.AiApplied);
        Assert.Equal(AiInterpretation.DeterministicExecutor, outcome.ExecutedBy);
        Assert.Equal(16, outcome.Interpretation.Requirements.MinRamGb);
        Assert.Contains("no provider", outcome.FallbackReason!);
    }

    [Fact]
    public async Task No_provider_registered_still_works()
    {
        var outcome = await RunAsync(null);

        Assert.False(outcome.AiApplied);
        Assert.Equal(AiInterpretation.DeterministicExecutor, outcome.ExecutedBy);
    }

    [Fact]
    public async Task Provider_failure_falls_back_to_deterministic_results()
    {
        var outcome = await RunAsync(new FakeInterpreter(true, _ => throw new HttpRequestException("provider down")));

        Assert.False(outcome.AiApplied);
        Assert.Equal(AiInterpretation.DeterministicExecutor, outcome.ExecutedBy);
        Assert.Contains("failed", outcome.FallbackReason!);
    }

    [Fact]
    public async Task Provider_timeout_falls_back_to_deterministic_results()
    {
        var outcome = await RunAsync(
            new FakeInterpreter(true, async token =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
                return null;
            }),
            TimeSpan.FromMilliseconds(50));

        Assert.False(outcome.AiApplied);
        Assert.Contains("timed out", outcome.FallbackReason!);
    }

    [Fact]
    public async Task Malformed_or_empty_provider_output_is_rejected()
    {
        var noRequirements = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(new AiRequirementSuggestion(null, ["ram"], 0.9, "fake"))));

        Assert.False(noRequirements.AiApplied);

        var emptyRequirements = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(new StructuredRequirements(), ["ram"], 0.9, "fake"))));

        Assert.False(emptyRequirements.AiApplied);
        Assert.Contains("empty", emptyRequirements.FallbackReason!);
    }

    [Fact]
    public async Task Invalid_requirements_are_rejected_instead_of_clamped()
    {
        var negativeRam = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(new StructuredRequirements { MinRamGb = -8 }, ["ram"], 0.9, "fake"))));

        Assert.False(negativeRam.AiApplied);
        Assert.Contains("range", negativeRam.FallbackReason!);

        var unknownCategory = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(new StructuredRequirements { CategoryCode = "spaceship" }, ["ship"], 0.9, "fake"))));

        Assert.False(unknownCategory.AiApplied);
        Assert.Contains("vocabulary", unknownCategory.FallbackReason!);

        var unknownBrand = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(new StructuredRequirements { Brand = "NotARealBrand" }, ["brand"], 0.9, "fake"))));

        Assert.False(unknownBrand.AiApplied);

        var reversedPrice = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(new StructuredRequirements { MinPrice = 5000, MaxPrice = 1000 }, ["price"], 0.9, "fake"))));

        Assert.False(reversedPrice.AiApplied);
    }

    [Fact]
    public async Task Invalid_first_proposal_is_retried_once_before_falling_back()
    {
        var calls = 0;

        var outcome = await RunAsync(new FakeInterpreter(true, _ =>
        {
            calls += 1;
            return Task.FromResult<AiRequirementSuggestion?>(calls == 1
                ? new AiRequirementSuggestion(new StructuredRequirements(), ["ram"], 0.9, "fake")
                : new AiRequirementSuggestion(new StructuredRequirements { CategoryCode = "laptops", MinRamGb = 16 }, ["16gb"], 0.8, "fake"));
        }));

        Assert.Equal(2, calls);
        Assert.True(outcome.AiApplied);
        Assert.Equal(16, outcome.Interpretation.Requirements.MinRamGb);
    }

    [Fact]
    public async Task Valid_provider_suggestion_is_applied_after_validation()
    {
        var outcome = await RunAsync(new FakeInterpreter(true, _ =>
            Task.FromResult<AiRequirementSuggestion?>(
                new AiRequirementSuggestion(
                    new StructuredRequirements { CategoryCode = "laptops", MinRamGb = 32, MaxPrice = 90000 },
                    ["32gb"],
                    0.72,
                    "fake"))));

        Assert.True(outcome.AiApplied);
        Assert.Equal(AiInterpretation.AiAssistedExecutor, outcome.ExecutedBy);
        Assert.Equal(32, outcome.Interpretation.Requirements.MinRamGb);
        Assert.Equal(90000, outcome.Interpretation.Requirements.MaxPrice);
        Assert.Contains(outcome.Interpretation.InterpretedTerms, term => term.Term == "32gb");
        Assert.DoesNotContain(outcome.Interpretation.InterpretedTerms, term => term.Meaning.Contains("fake", StringComparison.OrdinalIgnoreCase));
        Assert.Null(outcome.FallbackReason);
    }
}
