using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Explicit directional compatibility assertions for the demonstration catalogue.
/// <para>
/// These are labelled demo rules, not manufacturer-verified compatibility. Each assertion below is
/// derived only from port/connection facts that both source listings already record; no standard,
/// version or profile support is invented, and no manufacturer certification is claimed. Only
/// asserted directions are stored; every unasserted direction remains Unknown and is never inferred
/// from its reverse (OD-08, BR-13, LP-09).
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

    /// <summary>
    /// Keys resolve against the reviewed catalogue bundle. A missing product is skipped rather than
    /// guessed, so the seeder never invents a pairing for a product that is not present.
    /// </summary>
    private static readonly DemoAssertion[] Assertions =
    [
        new(
            "Acer", "NHQW8EK001", "ASUS", "XG129C", "works_with", CompatibilityOutcomeCodes.Compatible,
            "Demo rule derived from both source listings: the laptop records an HDMI 1.x output (\"1 x HDMI\") and the monitor records an HDMI input (\"1 x HDMI\"). A physical HDMI connection is required. No manufacturer certification is claimed.",
            []),
        new(
            "ASUS", "H7407BASM202W", "Apple", "MPNY3ZMA", "pairs_with", CompatibilityOutcomeCodes.Compatible,
            "Demo rule derived from both source listings: the laptop records \"Wireless/Bluetooth: Yes\" and the earphones record \"1 x Bluetooth 5.0\". No Bluetooth profile, codec or manufacturer certification is claimed.",
            []),
        // The following three assertions target the synthetic catalogue fixture that integration
        // tests seed through DemoCatalogueSeeder. They never match a production database because
        // those products are not part of the reviewed catalogue bundle.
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

    public static async Task<DemoCompatibilitySeedResult> SeedAsync(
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

        async Task UpsertAsync(DemoAssertion assertion)
        {
            var subject = products.FirstOrDefault(product =>
                product.BrandReference == assertion.SubjectBrand && product.ModelNumber == assertion.SubjectModel);
            var target = products.FirstOrDefault(product =>
                product.BrandReference == assertion.TargetBrand && product.ModelNumber == assertion.TargetModel);

            if (subject is null || target is null)
            {
                return;
            }

            var relationship = await context.CompatibilityRelationships
                .Include(item => item.Conditions)
                .FirstOrDefaultAsync(
                    item => item.SubjectProductId == subject.ProductId
                            && item.TargetProductId == target.ProductId
                            && item.RelationshipTypeCode == assertion.RelationshipTypeCode,
                    cancellationToken)
                .ConfigureAwait(false);

            if (relationship is null)
            {
                relationship = new CompatibilityRelationship
                {
                    SubjectProductId = subject.ProductId,
                    TargetProductId = target.ProductId,
                    RelationshipTypeCode = assertion.RelationshipTypeCode
                };

                context.CompatibilityRelationships.Add(relationship);
            }

            // Keep a re-run in sync with the current reviewed wording instead of leaving stale rows.
            relationship.OutcomeCode = assertion.OutcomeCode;
            relationship.SourceId = source.ProductSourceId;
            relationship.RuleId = rule.CompatibilityRuleId;
            relationship.Rationale = assertion.Rationale;
            relationship.RecordedAt = now;

            // Sync conditions in place. Clearing and re-adding the collection on a re-run makes EF
            // issue a delete followed by an insert of the same key, which fails the concurrency check.
            var existingConditions = relationship.Conditions
                .OrderBy(condition => condition.CompatibilityConditionId)
                .ToList();

            for (var index = 0; index < Math.Max(existingConditions.Count, assertion.Conditions.Length); index++)
            {
                if (index < existingConditions.Count && index < assertion.Conditions.Length)
                {
                    existingConditions[index].Description = assertion.Conditions[index];
                }
                else if (index < existingConditions.Count)
                {
                    context.CompatibilityConditions.Remove(existingConditions[index]);
                }
                else
                {
                    relationship.Conditions.Add(new CompatibilityCondition
                    {
                        ConditionCode = "requires_adapter",
                        Description = assertion.Conditions[index]
                    });
                }
            }
        }

        // The reviewed retailer catalogue already records ports and wireless capabilities. Derive
        // additional directional assertions from facts present on both products, never from a
        // manufacturer claim or a missing fact.
        //
        // Two of the hand-written anchors above target real catalogue products, and the derived pass
        // can produce the same pair. De-duplicate by (subject, target, type) before upserting, keeping
        // the derived assertion because it quotes the recorded facts. Without this, a fresh seed adds
        // a second row for the same pair because the just-added row is not visible to the per-assertion
        // database query until SaveChanges.
        var assertions = Assertions
            .Concat(await BuildRecordedFactAssertionsAsync(context, cancellationToken).ConfigureAwait(false))
            .GroupBy(assertion => (
                assertion.SubjectBrand,
                assertion.SubjectModel,
                assertion.TargetBrand,
                assertion.TargetModel,
                assertion.RelationshipTypeCode))
            .Select(group => group.Last())
            .ToList();

        foreach (var assertion in assertions)
        {
            await UpsertAsync(assertion).ConfigureAwait(false);
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var relationships = await context.CompatibilityRelationships
            .Where(item => item.RuleId == rule.CompatibilityRuleId)
            .Select(item => item.CompatibilityRelationshipId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var conditions = await context.CompatibilityConditions
            .CountAsync(
                condition => relationships.Contains(condition.CompatibilityRelationshipId),
                cancellationToken)
            .ConfigureAwait(false);

        return new DemoCompatibilitySeedResult(
            Rules: 1,
            Relationships: relationships.Count,
            Conditions: conditions,
            Message: relationships.Count == 0
                ? "No demo catalogue products matched the compatibility assertions; nothing was seeded."
                : "Demo compatibility assertions are sourced from the recorded port facts of both products and are not manufacturer verified.");
    }

    /// <summary>
    /// Builds assertions only from facts recorded by a retailer source on both products. The pair is
    /// skipped when either side has no recorded fact, so an absent port is never read as compatible.
    /// </summary>
    private static async Task<IReadOnlyList<DemoAssertion>> BuildRecordedFactAssertionsAsync(
        TechWiseDbContext context,
        CancellationToken cancellationToken)
    {
        var products = await context.Products
            .AsNoTracking()
            .Where(product => product.Category != null)
            .Select(product => new
            {
                product.ProductId,
                product.BrandReference,
                product.ModelNumber,
                product.Name,
                CategoryCode = product.Category!.CategoryCode
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var facts = await context.ProductFacts
            .AsNoTracking()
            .Where(fact => !fact.IsSuperseded
                && fact.PrimarySource != null
                && fact.PrimarySource.SourceTypeCode == ProductSourceTypeCodes.Retailer)
            .Select(fact => new { fact.ProductId, fact.FactName, fact.TextValue })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var factsByProduct = facts
            .GroupBy(fact => fact.ProductId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .GroupBy(fact => fact.FactName, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        nameGroup => nameGroup.Key,
                        nameGroup => nameGroup.First().TextValue,
                        StringComparer.OrdinalIgnoreCase));

        var assertions = new List<DemoAssertion>();
        var laptops = products.Where(product => product.CategoryCode == "laptops").ToList();
        var monitors = products.Where(product => product.CategoryCode == "monitors").ToList();
        var headphones = products.Where(product => product.CategoryCode == "headphones").ToList();

        foreach (var laptop in laptops)
        {
            if (!factsByProduct.TryGetValue(laptop.ProductId, out var laptopFacts))
            {
                continue;
            }

            var io = Fact(laptopFacts, "I/O");
            var wireless = Fact(laptopFacts, "Wireless/Bluetooth");
            var laptopHasHdmi = Contains(io, "HDMI");
            var laptopHasDisplayPort =
                Contains(io, "DisplayPort") || Contains(io, "DP") || Contains(io, "Thunderbolt");
            var laptopHasBluetooth =
                Contains(wireless, "Bluetooth")
                || string.Equals(wireless?.Trim(), "Yes", StringComparison.OrdinalIgnoreCase);

            if (laptopHasHdmi || laptopHasDisplayPort)
            {
                foreach (var monitor in monitors)
                {
                    if (!factsByProduct.TryGetValue(monitor.ProductId, out var monitorFacts))
                    {
                        continue;
                    }

                    var connectors = Fact(monitorFacts, "Connectors");
                    if (!Contains(connectors, "HDMI"))
                    {
                        continue;
                    }

                    var miniOrMicro =
                        Contains(connectors, "Mini HDMI") || Contains(connectors, "Micro HDMI");

                    if (laptopHasHdmi && !miniOrMicro)
                    {
                        assertions.Add(new DemoAssertion(
                            laptop.BrandReference,
                            laptop.ModelNumber,
                            monitor.BrandReference,
                            monitor.ModelNumber,
                            "works_with",
                            CompatibilityOutcomeCodes.Compatible,
                            "Demo rule derived from both source listings: the laptop records an HDMI connector "
                            + $"(\"{Snippet(io)}\") and the monitor records an HDMI connector (\"{Snippet(connectors)}\"). "
                            + "A physical HDMI connection is required. No manufacturer certification, HDMI version support, "
                            + "or cable certification is claimed.",
                            []));
                    }
                    else
                    {
                        var condition = miniOrMicro
                            ? "A cable or adapter matching the monitor's Mini/Micro HDMI connector is required. The source listings do not name a specific certified adapter."
                            : "A USB-C-to-HDMI adapter or cable that supports DisplayPort alt mode is required. The source listings do not name a specific certified adapter.";
                        var reason = laptopHasHdmi
                            ? "the laptop records HDMI but the monitor requires a Mini/Micro HDMI connection"
                            : "the laptop records no HDMI connector but records DisplayPort over USB-C, while the monitor records an HDMI connector";

                        assertions.Add(new DemoAssertion(
                            laptop.BrandReference,
                            laptop.ModelNumber,
                            monitor.BrandReference,
                            monitor.ModelNumber,
                            "works_with",
                            CompatibilityOutcomeCodes.Conditional,
                            $"Demo rule derived from both source listings: {reason}. "
                            + $"Laptop I/O: \"{Snippet(io)}\"; monitor connectors: \"{Snippet(connectors)}\". "
                            + "The connection therefore depends on the stated adapter; no certified adapter is named.",
                            [condition]));
                    }
                }
            }

            if (!laptopHasBluetooth)
            {
                continue;
            }

            foreach (var headphone in headphones)
            {
                if (!factsByProduct.TryGetValue(headphone.ProductId, out var headphoneFacts))
                {
                    continue;
                }

                var connectivity = Fact(headphoneFacts, "Connectivity");
                if (!Contains(connectivity, "Bluetooth"))
                {
                    continue;
                }

                assertions.Add(new DemoAssertion(
                    laptop.BrandReference,
                    laptop.ModelNumber,
                    headphone.BrandReference,
                    headphone.ModelNumber,
                    "pairs_with",
                    CompatibilityOutcomeCodes.Compatible,
                    "Demo rule derived from both source listings: the laptop records "
                    + $"\"Wireless/Bluetooth: {Snippet(wireless)}\" and the headphone records \"Connectivity: {Snippet(connectivity)}\". "
                    + "No Bluetooth profile, codec, version support, or manufacturer certification is claimed.",
                    []));
            }
        }

        return assertions;
    }

    private static string? Fact(IReadOnlyDictionary<string, string?> facts, string factName) =>
        facts.TryGetValue(factName, out var value) ? value : null;

    private static bool Contains(string? value, string term) =>
        value is not null && value.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string Snippet(string? value, int maxLength = 180)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "(not recorded)";
        }

        var text = value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }
}

/// <summary>Summary of a demo compatibility seed run.</summary>
public sealed record DemoCompatibilitySeedResult(int Rules, int Relationships, int Conditions, string Message);
