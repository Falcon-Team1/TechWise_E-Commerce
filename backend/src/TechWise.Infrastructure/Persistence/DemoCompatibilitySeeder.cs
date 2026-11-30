using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Explicit directional compatibility assertions for the demonstration catalogue.
/// <para>
/// These are labelled demo rules, not manufacturer-verified compatibility. Only three outcomes are
/// stored; every unasserted direction remains Unknown and is never inferred from its reverse
/// (OD-08, BR-13, LP-09).
/// </para>
/// </summary>
public static class DemoCompatibilitySeeder
{
    private const string SourceReference = "techwise-demo-compatibility/v1";
    private const string RuleCode = "demo-pairing-rules";

    private sealed record DemoAssertion(
        string SubjectBrand,
        string SubjectModel,
        string TargetBrand,
        string TargetModel,
        string RelationshipTypeCode,
        string OutcomeCode,
        string Rationale,
        string[] Conditions);

    private static readonly DemoAssertion[] Assertions =
    [
        new(
            "Falcon", "FS15-4060", "Vertex", "VV27-QHD", "works_with", CompatibilityOutcomeCodes.Compatible,
            "Demo rule: a discrete-GPU laptop and a QHD monitor are an illustrative pairing. No manufacturer certification is claimed.",
            []),
        new(
            "Nexus", "NP16-4070", "Vertex", "VV27-QHD", "works_with", CompatibilityOutcomeCodes.Conditional,
            "Demo rule: creator laptop and QHD monitor are an illustrative pairing only if an adapter is present.",
            ["An adapter matching the laptop's available display output is required; the demo facts do not record one."]),
        new(
            "Falcon", "FX9-256", "Falcon", "FB-PRO", "pairs_with", CompatibilityOutcomeCodes.Compatible,
            "Demo rule: smartphone and wireless earbuds are an illustrative pairing. No Bluetooth version is recorded by the demo facts.",
            [])
    ];

    public static async Task SeedAsync(
        TechWiseDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var source = await context.ProductSources
            .FirstOrDefaultAsync(item => item.SourceReference == SourceReference, cancellationToken)
            .ConfigureAwait(false);

        if (source is null)
        {
            source = new ProductSource
            {
                SourceTypeCode = "DemoDataset",
                SourceReference = SourceReference,
                PublisherName = "TechWise development seed",
                RetrievedAt = now
            };

            context.ProductSources.Add(source);
        }

        var rule = await context.CompatibilityRules
            .FirstOrDefaultAsync(item => item.RuleCode == RuleCode, cancellationToken)
            .ConfigureAwait(false);

        if (rule is null)
        {
            rule = new CompatibilityRule
            {
                RuleCode = RuleCode,
                VersionLabel = "v1",
                Description = "Illustrative deterministic pairing rules for the demo catalogue; not manufacturer verified.",
                IsActive = true
            };

            context.CompatibilityRules.Add(rule);
        }

        var products = await context.Products
            .Select(product => new { product.ProductId, product.BrandReference, product.ModelNumber })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var assertion in Assertions)
        {
            var subject = products.FirstOrDefault(product =>
                product.BrandReference == assertion.SubjectBrand && product.ModelNumber == assertion.SubjectModel);
            var target = products.FirstOrDefault(product =>
                product.BrandReference == assertion.TargetBrand && product.ModelNumber == assertion.TargetModel);

            if (subject is null || target is null)
            {
                continue;
            }

            var exists = await context.CompatibilityRelationships
                .AnyAsync(
                    relationship => relationship.SubjectProductId == subject.ProductId
                                   && relationship.TargetProductId == target.ProductId
                                   && relationship.RelationshipTypeCode == assertion.RelationshipTypeCode,
                    cancellationToken)
                .ConfigureAwait(false);

            if (exists)
            {
                continue;
            }

            var relationship = new CompatibilityRelationship
            {
                SubjectProductId = subject.ProductId,
                TargetProductId = target.ProductId,
                RelationshipTypeCode = assertion.RelationshipTypeCode,
                OutcomeCode = assertion.OutcomeCode,
                SourceId = source.ProductSourceId,
                RuleId = rule.CompatibilityRuleId,
                Rationale = assertion.Rationale,
                RecordedAt = now
            };

            foreach (var condition in assertion.Conditions)
            {
                relationship.Conditions.Add(new CompatibilityCondition
                {
                    ConditionCode = "requires_adapter",
                    Description = condition
                });
            }

            context.CompatibilityRelationships.Add(relationship);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
