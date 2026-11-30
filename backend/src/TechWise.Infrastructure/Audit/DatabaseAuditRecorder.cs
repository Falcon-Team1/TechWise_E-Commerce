using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TechWise.Application.Abstractions.Audit;
using TechWise.Application.Audit;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Audit;

/// <summary>
/// Durable, append-only audit sink (RL-42).
/// <para>
/// The audit event catalogue is still deferred (UD-06), so this recorder accepts whatever action
/// names the application supplies and defines no policy of its own. Metadata is sanitised before it
/// reaches the database, and a failure to write an audit row is logged but never allowed to crash
/// the business operation that produced it.
/// </para>
/// </summary>
public sealed class DatabaseAuditRecorder(
    IDbContextFactory<TechWiseDbContext> contextFactory,
    ILogger<DatabaseAuditRecorder> logger,
    TimeProvider timeProvider) : IAuditRecorder
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public void Record(AuditEvent auditEvent)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        try
        {
            using var context = contextFactory.CreateDbContext();

            var metadata = AuditMetadataPolicy.Sanitize(auditEvent.Metadata);

            context.AuditRecords.Add(new AuditRecord
            {
                Action = auditEvent.Action,
                TargetType = auditEvent.TargetType,
                TargetId = auditEvent.TargetId,
                Outcome = auditEvent.Outcome,
                ActorUserId = Guid.TryParse(auditEvent.ActorUserId, out var actorId) ? actorId : null,
                CorrelationId = auditEvent.CorrelationId,
                EventAt = auditEvent.OccurredAtUtc ?? timeProvider.GetUtcNow(),
                MetadataJson = metadata.Count == 0 ? null : JsonSerializer.Serialize(metadata, SerializerOptions)
            });

            context.SaveChanges();
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Durable audit write failed for action={Action} target={TargetType}. durable={IsPersisted}",
                auditEvent.Action,
                auditEvent.TargetType,
                false);
        }
    }
}
