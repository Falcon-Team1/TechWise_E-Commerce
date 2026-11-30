using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Audit;

namespace TechWise.Infrastructure.Audit;

/// <summary>
/// Non-durable audit sink. It writes one structured, redacted log record and states explicitly
/// that the record is not persisted. Durable append-only storage (RL-42) is blocked by the DBMS
/// decision (UD-01) and the audit event catalogue (UD-06).
/// </summary>
public sealed class LoggingAuditRecorder(
    ILogger<LoggingAuditRecorder> logger,
    TimeProvider timeProvider) : IAuditRecorder
{
    public void Record(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        logger.LogInformation(
            "Audit action={Action} target={TargetType}:{TargetId} outcome={Outcome} actor={ActorUserId} correlation={CorrelationId} occurredAt={OccurredAtUtc} durable={IsPersisted} metadata={Metadata}",
            auditEvent.Action,
            auditEvent.TargetType,
            auditEvent.TargetId ?? "-",
            auditEvent.Outcome,
            auditEvent.ActorUserId ?? "anonymous",
            auditEvent.CorrelationId ?? "-",
            auditEvent.OccurredAtUtc ?? timeProvider.GetUtcNow(),
            false,
            AuditMetadataPolicy.Sanitize(auditEvent.Metadata));
    }
}
