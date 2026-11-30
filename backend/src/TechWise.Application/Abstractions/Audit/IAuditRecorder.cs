namespace TechWise.Application.Abstractions.Audit;

/// <summary>
/// One auditable action. The target is a type + identifier pair (RL-42), not a polymorphic
/// reference to every possible entity. <see cref="Metadata"/> must never carry secrets or
/// unnecessary personal data.
/// </summary>
public sealed record AuditEvent(
    string Action,
    string TargetType,
    string? TargetId,
    string Outcome,
    string? ActorUserId = null,
    string? CorrelationId = null,
    DateTimeOffset? OccurredAtUtc = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>
/// Append-only audit boundary (RL-42).
/// <para>
/// The audit event catalogue is an open decision (UD-06), so this phase defines the recorder
/// contract and a non-durable sink only. It intentionally defines no specific event names.
/// </para>
/// </summary>
public interface IAuditRecorder
{
    void Record(AuditEvent auditEvent);
}
