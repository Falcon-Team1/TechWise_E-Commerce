using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Audit;
using TechWise.Infrastructure.Audit;

namespace TechWise.Api.Tests;

public sealed class AuditTests
{
    [Fact]
    public void SensitiveMetadataKeys_AreRemoved()
    {
        var sanitized = AuditMetadataPolicy.Sanitize(new Dictionary<string, string>
        {
            ["password"] = "sentinel-password",
            ["access_token"] = "sentinel-token",
            ["Connection-String"] = "sentinel-connection",
            ["Authorization"] = "Bearer sentinel",
            ["correlationId"] = "correlation-1",
            ["reason"] = "role changed"
        });

        Assert.Equal(2, sanitized.Count);
        Assert.Equal("correlation-1", sanitized["correlationId"]);
        Assert.Equal("role changed", sanitized["reason"]);
        Assert.DoesNotContain(sanitized.Keys, key => AuditMetadataPolicy.IsSensitiveKey(key));
    }

    [Fact]
    public void Recorder_NeverWritesSecretValues()
    {
        var logger = new RecordingLogger<LoggingAuditRecorder>();

        var recorder = new LoggingAuditRecorder(logger, TimeProvider.System);
        recorder.Record(new AuditEvent(
            Action: "probe.action",
            TargetType: "Role",
            TargetId: "Customer",
            Outcome: "succeeded",
            ActorUserId: "user-1",
            CorrelationId: "correlation-1",
            Metadata: new Dictionary<string, string>
            {
                ["password"] = "sentinel-password",
                ["note"] = "kept"
            }));

        var message = Assert.Single(logger.Messages);
        Assert.Contains("probe.action", message);
        Assert.Contains("kept", message);
        Assert.DoesNotContain("sentinel-password", message);
        Assert.Contains("durable=False", message);
    }

    [Fact]
    public void Recorder_StampsTimeAndAllowsAnonymousActor()
    {
        var now = new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
        var logger = new RecordingLogger<LoggingAuditRecorder>();

        var recorder = new LoggingAuditRecorder(logger, new FixedTimeProvider(now));
        recorder.Record(new AuditEvent(
            Action: "probe.anonymous",
            TargetType: "Probe",
            TargetId: null,
            Outcome: "denied"));

        var message = Assert.Single(logger.Messages);
        Assert.Contains("anonymous", message);
        Assert.Contains("2026", message);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
