using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Ai;

namespace TechWise.Infrastructure.Ai;

/// <summary>
/// Provider adapter for an OpenAI-compatible chat-completions API.
/// <para>
/// The adapter is the only place that talks to an AI provider. It never decides product truth:
/// every proposal it returns is validated by the application layer before use
/// (implementation/06_AI_BOUNDARIES.md). Configuration is read from environment variables or the
/// <c>Ai</c> configuration section; the API key is sent only in an HTTP header and is never logged,
/// returned to the browser, or written to the database.
/// </para>
/// </summary>
public sealed class AiInterpretationService : IAiInterpretationService
{
    private const string DefaultBaseUrl = "https://api.openai.com/v1/";
    private const string OpenRouterBaseUrl = "https://openrouter.ai/api/v1/";

    private readonly AiOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AiInterpretationService> _logger;

    public AiInterpretationService(
        AiOptions options,
        IHttpClientFactory httpClientFactory,
        ILogger<AiInterpretationService> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public string ProviderName => _options.Provider ?? "Not configured";

    public string ModelName => _options.Model ?? ProviderName;

    public bool IsConfigured => _options.IsConfigured;

    private TimeSpan Timeout =>
        TimeSpan.FromSeconds(_options.TimeoutSeconds <= 0 ? 10 : _options.TimeoutSeconds);

    public async Task<string?> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default,
        int? maxTokens = null,
        double? temperature = null)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(userPrompt))
        {
            return null;
        }

        // JSON answer, question wording and grounded recommendations all follow a potentially long
        // reasoning phase. Leave enough room that the JSON is never cut off mid-object.
        return await CompleteChatAsync(
                systemPrompt,
                userPrompt,
                maxTokens: maxTokens is > 0 ? maxTokens.Value : 2000,
                temperature: temperature ?? 0.2,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<string?> CompleteChatAsync(
        string systemPrompt,
        string userPrompt,
        int maxTokens,
        double temperature,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;

        // Bound cost and abuse before creating an outbound request. Deterministic callers fall back
        // when null is returned, so an oversized prompt can never break a customer journey.
        var promptLimit = _options.MaxPromptChars <= 0 ? 4000 : _options.MaxPromptChars;
        if (systemPrompt.Length + userPrompt.Length > promptLimit)
        {
            _logger.LogWarning(
                "AI request rejected: prompt length {PromptLength} exceeds configured limit {Limit}.",
                systemPrompt.Length + userPrompt.Length,
                promptLimit);
            return null;
        }

        var client = _httpClientFactory.CreateClient("TechWiseAi");
        client.Timeout = Timeout;

        // Three retries each honouring the per-request timeout can outlive the browser's search
        // budget. Cap the whole attempt sequence so the deterministic fallback still returns while
        // the shopper is waiting, even when the provider is rate-limited.
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var attemptToken = budget.Token;

        var endpoint = ResolveEndpoint();
        var payloadObject = new Dictionary<string, object?>
        {
            ["model"] = _options.Model,
            ["messages"] = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            },
            ["temperature"] = temperature,
            ["max_tokens"] = maxTokens
        };

        if (IsOpenRouter())
        {
            // OpenRouter reasoning models may otherwise spend the whole completion budget on hidden
            // reasoning and return null content. A bounded reasoning allowance keeps latency and
            // token use predictable while leaving room for the JSON answer. Non-reasoning models
            // ignore this hint.
            payloadObject["reasoning"] = new { max_tokens = _options.ReasoningMaxTokens };
        }

        var payload = JsonSerializer.Serialize(payloadObject);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = new StringContent(payload, Encoding.UTF8, "application/json")
                };

                if (IsAzureStyle())
                {
                    request.Headers.TryAddWithoutValidation("api-key", _options.ApiKey);
                }
                else
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

                    if (IsOpenRouter())
                    {
                        // Optional OpenRouter attribution header. It contains no secret and is not
                        // required for the request to succeed.
                        request.Headers.TryAddWithoutValidation("X-Title", "TechWise");
                    }
                }

                using var response = await client.SendAsync(request, attemptToken).ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(attemptToken).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    var retryable = response.StatusCode is HttpStatusCode.TooManyRequests
                        or HttpStatusCode.InternalServerError
                        or HttpStatusCode.BadGateway
                        or HttpStatusCode.ServiceUnavailable
                        or HttpStatusCode.GatewayTimeout;

                    if (retryable && attempt < maxAttempts)
                    {
                        var delay = RetryDelay(response, attempt);

                        _logger.LogWarning(
                            "AI provider {Provider} returned status {StatusCode}; retrying in {DelayMs} ms (attempt {Attempt}/{MaxAttempts}).",
                            ProviderName,
                            (int)response.StatusCode,
                            (int)delay.TotalMilliseconds,
                            attempt,
                            maxAttempts);

                        await Task.Delay(delay, attemptToken).ConfigureAwait(false);
                        continue;
                    }

                    _logger.LogWarning(
                        "AI provider {Provider} returned status {StatusCode}; deterministic behaviour will be used.",
                        ProviderName,
                        (int)response.StatusCode);

                    if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    {
                        _logger.LogWarning("AI provider rejected the configured credential.");
                    }

                    return null;
                }

                using var document = JsonDocument.Parse(body);

                if (!document.RootElement.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0
                    || !choices[0].TryGetProperty("message", out var message)
                    || !message.TryGetProperty("content", out var contentElement))
                {
                    _logger.LogWarning("AI provider {Provider} returned a response without message content.", ProviderName);
                    return null;
                }

                var content = contentElement.GetString();
                return string.IsNullOrWhiteSpace(content) ? null : content;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The caller abandoned the request. Surface cancellation instead of pretending the
                // provider answered.
                throw;
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("AI provider {Provider} timed out or exhausted its total budget.", ProviderName);
                return null;
            }
            catch (HttpRequestException exception) when (attempt < maxAttempts)
            {
                _logger.LogWarning(
                    "AI provider {Provider} is unreachable ({ExceptionType}); retrying (attempt {Attempt}/{MaxAttempts}).",
                    ProviderName,
                    exception.GetType().Name,
                    attempt,
                    maxAttempts);

                await Task.Delay(TimeSpan.FromMilliseconds(150 * attempt), attemptToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // The exception message can contain request details, so only the type is logged.
                _logger.LogWarning("AI provider {Provider} failed with {ExceptionType}.", ProviderName, exception.GetType().Name);
                return null;
            }
        }

        _logger.LogWarning(
            "AI provider {Provider} did not answer after {MaxAttempts} attempts; deterministic behaviour will be used.",
            ProviderName,
            maxAttempts);

        return null;
    }

    /// <summary>
    /// Honours a provider's Retry-After header when present, but caps the wait so a shopper never
    /// waits behind a long provider backoff. The request already runs under the configured timeout.
    /// </summary>
    private static TimeSpan RetryDelay(HttpResponseMessage response, int attempt)
    {
        if (response.Headers.RetryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return delta > TimeSpan.FromSeconds(2) ? TimeSpan.FromSeconds(2) : delta;
        }

        return TimeSpan.FromMilliseconds(250 * attempt);
    }

    private Uri ResolveEndpoint()
    {
        var fallback = IsOpenRouter() ? OpenRouterBaseUrl : DefaultBaseUrl;
        var configured = string.IsNullOrWhiteSpace(_options.BaseUrl) ? fallback : _options.BaseUrl.Trim();
        var baseUri = new Uri(configured.EndsWith('/') ? configured : configured + "/", UriKind.Absolute);

        if (IsAzureStyle())
        {
            var deployment = Uri.EscapeDataString(_options.Model ?? string.Empty);
            var apiVersion = string.IsNullOrWhiteSpace(_options.ApiVersion) ? "2024-06-01" : _options.ApiVersion;
            return new Uri(baseUri, $"openai/deployments/{deployment}/chat/completions?api-version={apiVersion}");
        }

        if (configured.Contains("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            return baseUri;
        }

        return new Uri(baseUri, "chat/completions");
    }

    private bool IsAzureStyle() =>
        string.Equals(_options.Provider, "azure-openai", StringComparison.OrdinalIgnoreCase)
        || string.Equals(_options.Provider, "azure", StringComparison.OrdinalIgnoreCase);

    private bool IsOpenRouter() =>
        string.Equals(_options.Provider, "openrouter", StringComparison.OrdinalIgnoreCase)
        || string.Equals(_options.Provider, "open-router", StringComparison.OrdinalIgnoreCase);

}
