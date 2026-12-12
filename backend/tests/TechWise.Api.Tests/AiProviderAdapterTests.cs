using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TechWise.Application.Abstractions.Ai;
using TechWise.Infrastructure.Ai;

namespace TechWise.Api.Tests;

/// <summary>
/// The provider adapter is exercised with a fake transport: request headers and JSON, response
/// content, retry on transient provider errors, and safe behaviour for rejected credentials or a
/// malformed body. No external network call and no real key are involved.
/// </summary>
public sealed class AiProviderAdapterTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, int, HttpResponseMessage> respond;

        public RecordingHandler(Func<HttpRequestMessage, int, HttpResponseMessage> respond)
        {
            this.respond = respond;
        }

        public int Calls { get; private set; }

        public string? Body { get; private set; }

        public string? Authorization { get; private set; }

        public string? XTitle { get; private set; }

        public Uri? RequestUri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls += 1;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            XTitle = request.Headers.TryGetValues("X-Title", out var titles) ? string.Join(",", titles) : null;
            RequestUri = request.RequestUri;
            return respond(request, Calls);
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static AiInterpretationService Create(RecordingHandler handler) =>
        new(
            new AiOptions
            {
                Provider = "openai",
                ApiKey = "test-key-never-real",
                Model = "test-model",
                BaseUrl = "https://ai.example/v1/",
                TimeoutSeconds = 5
            },
            new StubFactory(handler),
            NullLogger<AiInterpretationService>.Instance);

    private static AiInterpretationService CreateOpenRouter(RecordingHandler handler) =>
        new(
            new AiOptions
            {
                Provider = "openrouter",
                ApiKey = "test-key-never-real",
                Model = "nvidia/nemotron-3.5-lightning:free",
                TimeoutSeconds = 30
            },
            new StubFactory(handler),
            NullLogger<AiInterpretationService>.Instance);

    private static HttpResponseMessage Json(string content) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    choices = new[] { new { message = new { role = "assistant", content } } }
                }),
                Encoding.UTF8,
                "application/json")
        };

    [Fact]
    public async Task Sends_bearer_request_and_returns_the_model_content()
    {
        var handler = new RecordingHandler((_, _) => Json("""{"answer":"grounded"}"""));

        var content = await Create(handler).CompleteAsync("system prompt", "user prompt");

        Assert.Equal("""{"answer":"grounded"}""", content);
        Assert.Equal(1, handler.Calls);
        Assert.Equal("Bearer test-key-never-real", handler.Authorization);
        Assert.Equal("https://ai.example/v1/chat/completions", handler.RequestUri!.ToString());
        Assert.Contains("\"model\":\"test-model\"", handler.Body);
        Assert.Contains("\"max_tokens\"", handler.Body);
        Assert.DoesNotContain("test-key-never-real", handler.Body);
    }

    [Fact]
    public async Task OpenRouter_uses_default_endpoint_model_bearer_header_and_reasoning_cap()
    {
        var handler = new RecordingHandler((_, _) => Json("""{"ok":true}"""));

        var service = CreateOpenRouter(handler);
        var content = await service.CompleteAsync("system prompt", "user prompt", maxTokens: 2500);

        Assert.True(service.IsConfigured);
        Assert.Equal("https://openrouter.ai/api/v1/chat/completions", handler.RequestUri!.ToString());
        Assert.Equal("Bearer test-key-never-real", handler.Authorization);
        Assert.Equal("TechWise", handler.XTitle);
        Assert.Contains("\"model\":\"nvidia/nemotron-3.5-lightning:free\"", handler.Body);
        Assert.Contains("\"reasoning\"", handler.Body);
        Assert.Contains("\"max_tokens\":2500", handler.Body);
        Assert.DoesNotContain("test-key-never-real", handler.Body);
        Assert.Equal("""{"ok":true}""", content);
    }

    [Fact]
    public async Task Retries_transient_provider_failure_then_succeeds()
    {
        var handler = new RecordingHandler((_, call) => call == 1
            ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            : Json("ok"));

        var content = await Create(handler).CompleteAsync("system", "user");

        Assert.Equal("ok", content);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task Does_not_retry_rejected_credentials()
    {
        var handler = new RecordingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        Assert.Null(await Create(handler).CompleteAsync("system", "user"));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Response_without_message_content_returns_null()
    {
        var handler = new RecordingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"choices":[]}""", Encoding.UTF8, "application/json")
        });

        Assert.Null(await Create(handler).CompleteAsync("system", "user"));
    }

    [Fact]
    public async Task Empty_prompt_is_rejected_without_calling_the_provider()
    {
        var handler = new RecordingHandler((_, _) => Json("unused"));

        Assert.Null(await Create(handler).CompleteAsync("system", "   "));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Gives_up_after_three_server_errors_and_returns_null()
    {
        var handler = new RecordingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.BadGateway));

        Assert.Null(await CreateOpenRouter(handler).CompleteAsync("system", "user"));
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Provider_timeout_returns_null_instead_of_throwing()
    {
        var handler = new RecordingHandler((_, _) => throw new TaskCanceledException("simulated provider timeout"));

        Assert.Null(await CreateOpenRouter(handler).CompleteAsync("system", "user"));
    }

    [Fact]
    public void Configuration_requires_provider_key_and_model_without_defaults()
    {
        Assert.False(new AiOptions().IsConfigured);
        Assert.False(new AiOptions { Provider = "openai", Model = "m" }.IsConfigured);
        Assert.True(new AiOptions { Provider = "openai", ApiKey = "key", Model = "m" }.IsConfigured);
    }
}
