using Microsoft.EntityFrameworkCore;
using TechWise.Application.Compatibility;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Compatibility;

/// <summary>
/// Deterministic compatibility evaluation over stored assertions.
/// <para>
/// Absence of an assertion is reported as <c>Unknown</c>, never as incompatible, and the reverse
/// direction is never inferred (OD-08, LP-09, BR-13). Conditions attached to a Conditional
/// assertion are always returned so the client can show what must hold.
/// </para>
/// </summary>
public sealed class CompatibilityService(TechWiseDbContext context) : ICompatibilityService
{
    public async Task<CompatibilityVerdict?> EvaluateAsync(
        Guid subjectProductId,
        Guid targetProductId,
        string? relationshipType,
        CancellationToken cancellationToken = default)
    {
        var products = await context.Products
            .AsNoTracking()
            .Where(product => product.ProductId == subjectProductId || product.ProductId == targetProductId)
            .Select(product => new
            {
                product.ProductId,
                product.Name,
                SupportsCompatibility = product.Category != null && product.Category.SupportsCompatibility
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var subject = products.FirstOrDefault(product => product.ProductId == subjectProductId);
        var target = products.FirstOrDefault(product => product.ProductId == targetProductId);

        if (subject is null || target is null)
        {
            return null;
        }

        if (!subject.SupportsCompatibility || !target.SupportsCompatibility)
        {
            var unsupported = !subject.SupportsCompatibility ? subject.Name : target.Name;

            return new CompatibilityVerdict(
                subjectProductId,
                subject.Name,
                targetProductId,
                target.Name,
                relationshipType ?? "compatible_with",
                CompatibilityOutcomes.NotApplicable,
                IsUnknown: false,
                Conditions: [],
                Explanation:
                    $"Compatibility is not a supported question for {unsupported}'s category. "
                    + "This is not an unknown assertion and must not be read as compatible or incompatible.",
                SourceReference: null,
                RecordedAt: null,
                IsNotApplicable: true);
        }

        var query = context.CompatibilityRelationships
            .AsNoTracking()
            .Include(relationship => relationship.Conditions)
            .Include(relationship => relationship.Source)
            .Where(relationship =>
                relationship.SubjectProductId == subjectProductId
                && relationship.TargetProductId == targetProductId);

        if (!string.IsNullOrWhiteSpace(relationshipType))
        {
            var type = relationshipType.Trim();
            query = query.Where(relationship => relationship.RelationshipTypeCode == type);
        }

        var assertion = await query
            .OrderByDescending(relationship => relationship.RecordedAt)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (assertion is null)
        {
            return new CompatibilityVerdict(
                subjectProductId,
                subject.Name,
                targetProductId,
                target.Name,
                relationshipType ?? "compatible_with",
                CompatibilityOutcomes.Unknown,
                IsUnknown: true,
                Conditions: [],
                Explanation: "No compatibility assertion exists for this direction. Unknown is not the same as incompatible.",
                SourceReference: null,
                RecordedAt: null);
        }

        return new CompatibilityVerdict(
            subjectProductId,
            subject.Name,
            targetProductId,
            target.Name,
            assertion.RelationshipTypeCode,
            assertion.OutcomeCode,
            IsUnknown: false,
            Conditions: assertion.Conditions.Select(condition => condition.Description).ToList(),
            Explanation: assertion.Rationale ?? $"Recorded assertion with outcome {assertion.OutcomeCode}.",
            SourceReference: assertion.Source?.SourceReference,
            RecordedAt: assertion.RecordedAt);
    }

    public async Task<IReadOnlyList<CompatibilityVerdict>> GetAssertionsAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var rows = await context.CompatibilityRelationships
            .AsNoTracking()
            .Include(relationship => relationship.Conditions)
            .Include(relationship => relationship.Source)
            .Include(relationship => relationship.SubjectProduct)
            .Include(relationship => relationship.TargetProduct)
            .Where(relationship =>
                relationship.SubjectProductId == productId || relationship.TargetProductId == productId)
            .OrderByDescending(relationship => relationship.RecordedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(assertion => new CompatibilityVerdict(
                assertion.SubjectProductId,
                assertion.SubjectProduct?.Name ?? string.Empty,
                assertion.TargetProductId,
                assertion.TargetProduct?.Name ?? string.Empty,
                assertion.RelationshipTypeCode,
                assertion.OutcomeCode,
                IsUnknown: false,
                Conditions: assertion.Conditions.Select(condition => condition.Description).ToList(),
                Explanation: assertion.Rationale ?? $"Recorded assertion with outcome {assertion.OutcomeCode}.",
                SourceReference: assertion.Source?.SourceReference,
                RecordedAt: assertion.RecordedAt))
            .ToList();
    }
}
