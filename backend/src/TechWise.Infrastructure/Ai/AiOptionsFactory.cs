using Microsoft.Extensions.Configuration;
using TechWise.Application.Abstractions.Ai;

namespace TechWise.Infrastructure.Ai;

/// <summary>
/// Reads AI provider configuration from environment variables first (AI_PROVIDER, AI_API_KEY,
/// AI_MODEL, AI_BASE_URL, AI_API_VERSION, AI_TIMEOUT_SECONDS) and then from the <c>Ai</c>
/// configuration section. No secret ever has a default or a source-controlled value.
/// </summary>
public static class AiOptionsFactory
{
    public static AiOptions FromConfiguration(IConfiguration? configuration)
    {
        var section = configuration?.GetSection("Ai");

        var provider = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_PROVIDER"),
            section?["Provider"]);

        var apiKey = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_API_KEY"),
            section?["ApiKey"]);

        var model = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_MODEL"),
            section?["Model"]);

        var baseUrl = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_BASE_URL"),
            section?["BaseUrl"]);

        var apiVersion = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_API_VERSION"),
            section?["ApiVersion"]);

        var timeoutRaw = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_TIMEOUT_SECONDS"),
            section?["TimeoutSeconds"]);

        var maxPromptRaw = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_MAX_PROMPT_CHARS"),
            section?["MaxPromptChars"]);

        var reasoningRaw = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AI_REASONING_MAX_TOKENS"),
            section?["ReasoningMaxTokens"]);

        return new AiOptions
        {
            Provider = provider,
            ApiKey = apiKey,
            Model = model,
            BaseUrl = baseUrl,
            ApiVersion = apiVersion,
            TimeoutSeconds = int.TryParse(timeoutRaw, out var timeout) && timeout > 0 ? timeout : 10,
            MaxPromptChars = int.TryParse(maxPromptRaw, out var maxPrompt) && maxPrompt > 0 ? maxPrompt : 20_000,
            ReasoningMaxTokens = int.TryParse(reasoningRaw, out var reasoning) && reasoning > 0 ? reasoning : 700
        };
    }

    private static string? FirstNonEmpty(string? first, string? second) =>
        !string.IsNullOrWhiteSpace(first) ? first.Trim() : string.IsNullOrWhiteSpace(second) ? null : second.Trim();
}
