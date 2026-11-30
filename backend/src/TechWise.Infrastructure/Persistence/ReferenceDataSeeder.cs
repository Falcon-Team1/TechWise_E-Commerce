using Microsoft.EntityFrameworkCore;
using TechWise.Domain.Access;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Persistence;

/// <summary>
/// Reference data required by the confirmed role model and the deterministic decision engine.
/// <para>
/// This is the only data the application seeds automatically when explicitly asked to
/// (<c>--seed</c>). It is reference data, not product truth. Demo catalogue data is seeded
/// separately and is clearly labelled as demo (see <see cref="DemoCatalogueSeeder"/>).
/// </para>
/// </summary>
public static class ReferenceDataSeeder
{
    /// <summary>Permissions granted to each confirmed role. Roles are not ownership (BR-17).</summary>
    private static readonly (string Code, string Description, string[] Roles)[] PermissionMap =
    [
        ("catalog.read", "Read product catalogue and product truth.", [AccessRole.Customer, AccessRole.Seller, AccessRole.Reviewer, AccessRole.Administrator]),
        ("catalog.write", "Create and update product catalogue entries.", [AccessRole.Administrator]),
        ("asset.read.own", "Read the authenticated user's own product assets.", [AccessRole.Customer, AccessRole.Seller, AccessRole.Reviewer, AccessRole.Administrator]),
        ("asset.usage.write", "Record usage observations for an owned asset.", [AccessRole.Customer, AccessRole.Seller]),
        ("review.write", "Submit a review for a product the user owns.", [AccessRole.Customer, AccessRole.Seller]),
        ("listing.write", "Create and manage the user's own resale listings.", [AccessRole.Seller, AccessRole.Customer]),
        ("evidence.submit", "Submit evidence for an owned asset or listing.", [AccessRole.Seller, AccessRole.Customer]),
        ("evidence.assess", "Assess submitted evidence and listing eligibility.", [AccessRole.Reviewer, AccessRole.Administrator]),
        ("condition.assess", "Record a platform condition assessment.", [AccessRole.Reviewer, AccessRole.Administrator]),
        ("decision.evaluate", "Run the deterministic purchase decision engine.", [AccessRole.Customer, AccessRole.Seller, AccessRole.Reviewer, AccessRole.Administrator]),
        ("dispute.manage", "Raise and resolve blocking conditions and disputes.", [AccessRole.Reviewer, AccessRole.Administrator]),
        ("admin.users", "Administer user accounts and role assignments.", [AccessRole.Administrator])
    ];

    public static async Task SeedAsync(TechWiseDbContext context, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        var roles = await SeedRolesAsync(context, now, cancellationToken).ConfigureAwait(false);
        await SeedPermissionsAsync(context, roles, now, cancellationToken).ConfigureAwait(false);
        var categories = await SeedCategoriesAsync(context, cancellationToken).ConfigureAwait(false);
        await SeedAttributesAsync(context, categories, cancellationToken).ConfigureAwait(false);
        await SeedAttributeAllowedValuesAsync(context, cancellationToken).ConfigureAwait(false);
        await SeedEvidenceRequirementsAsync(context, cancellationToken).ConfigureAwait(false);
        await SeedDecisionCriteriaAsync(context, now, cancellationToken).ConfigureAwait(false);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Dictionary<string, Role>> SeedRolesAsync(
        TechWiseDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var displayNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [AccessRole.Customer] = "Customer",
            [AccessRole.Seller] = "Seller",
            [AccessRole.Reviewer] = "Reviewer",
            [AccessRole.Administrator] = "Administrator"
        };

        var existing = await context.Roles.ToDictionaryAsync(role => role.RoleCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        foreach (var roleCode in AccessRole.All)
        {
            if (existing.ContainsKey(roleCode))
            {
                continue;
            }

            var role = new Role
            {
                RoleCode = roleCode,
                DisplayName = displayNames[roleCode],
                Description = $"Confirmed TechWise role: {roleCode}."
            };

            context.Roles.Add(role);
            existing[roleCode] = role;
        }

        _ = now;
        return existing;
    }

    private static async Task SeedPermissionsAsync(
        TechWiseDbContext context,
        IReadOnlyDictionary<string, Role> roles,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var existingPermissions = await context.Permissions
            .ToDictionaryAsync(permission => permission.PermissionCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var existingGrants = await context.RolePermissionAssignments
            .Where(assignment => assignment.EndedAt == null)
            .Select(assignment => new { assignment.RoleId, assignment.PermissionId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var granted = existingGrants.Select(grant => (grant.RoleId, grant.PermissionId)).ToHashSet();

        foreach (var (code, description, roleCodes) in PermissionMap)
        {
            if (!existingPermissions.TryGetValue(code, out var permission))
            {
                permission = new Permission { PermissionCode = code, Description = description };
                context.Permissions.Add(permission);
                existingPermissions[code] = permission;
            }

            foreach (var roleCode in roleCodes)
            {
                if (!roles.TryGetValue(roleCode, out var role))
                {
                    continue;
                }

                if (granted.Contains((role.RoleId, permission.PermissionId)))
                {
                    continue;
                }

                context.RolePermissionAssignments.Add(new RolePermissionAssignment
                {
                    RoleId = role.RoleId,
                    PermissionId = permission.PermissionId,
                    AssignedAt = now
                });
            }
        }
    }

    private static async Task SeedAttributeAllowedValuesAsync(
        TechWiseDbContext context,
        CancellationToken cancellationToken)
    {
        var definitions = await context.AttributeDefinitions
            .Include(definition => definition.PrimaryCategory)
            .Include(definition => definition.AllowedValues)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var allowed = new Dictionary<string, string[]>
        {
            ["size"] = ["XS", "S", "M", "L", "XL", "XXL"],
            ["gender"] = ["Men", "Women", "Unisex", "Kids"],
            ["season"] = ["Spring", "Summer", "Autumn", "Winter", "All-season"],
            ["material"] = ["Cotton", "Polyester", "Chiffon", "Wool", "Linen", "Fleece"],
            ["skin_type"] = ["Normal", "Dry", "Oily", "Combination", "Sensitive"],
            ["energy_class"] = ["A+", "A++", "A+++"]
        };

        foreach (var definition in definitions)
        {
            if (!allowed.TryGetValue(definition.AttributeCode, out var values))
            {
                continue;
            }

            var existing = definition.AllowedValues
                .Select(value => value.AllowedValueCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            for (var index = 0; index < values.Length; index++)
            {
                if (existing.Contains(values[index]))
                {
                    continue;
                }

                context.AttributeAllowedValues.Add(new AttributeAllowedValue
                {
                    AttributeDefinitionId = definition.AttributeDefinitionId,
                    AllowedValueCode = values[index],
                    DisplayOrder = index + 1
                });
            }
        }
    }

    /// <summary>
    /// Category evidence policy for second-life listing eligibility. A receipt is mandatory; a
    /// device photograph is useful but optional. The matrix is deliberately small and explicit.
    /// </summary>
    private static async Task SeedEvidenceRequirementsAsync(
        TechWiseDbContext context,
        CancellationToken cancellationToken)
    {
        var categoryIds = await context.Categories
            .AsNoTracking()
            .Select(category => category.CategoryId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existing = await context.EvidenceRequirements
            .AsNoTracking()
            .Select(requirement => new { requirement.PrimaryCategoryId, requirement.PurposeCode, requirement.EvidenceTypeCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var keys = existing
            .Select(item => (item.PrimaryCategoryId, item.PurposeCode, item.EvidenceTypeCode))
            .ToHashSet();

        var policies = new (string EvidenceTypeCode, bool IsMandatory, string Description)[]
        {
            (EvidenceTypeCodes.Receipt, true, "A receipt or order record for the original platform acquisition."),
            (EvidenceTypeCodes.DevicePhoto, false, "A photograph of the physical device, where one is available.")
        };

        foreach (var categoryId in categoryIds)
        {
            foreach (var (evidenceTypeCode, isMandatory, description) in policies)
            {
                if (keys.Contains((categoryId, EvidencePurposeCodes.ListingEligibility, evidenceTypeCode)))
                {
                    continue;
                }

                context.EvidenceRequirements.Add(new EvidenceRequirement
                {
                    PrimaryCategoryId = categoryId,
                    PurposeCode = EvidencePurposeCodes.ListingEligibility,
                    EvidenceTypeCode = evidenceTypeCode,
                    PolicyReference = "policy/second-life/evidence-v1",
                    IsMandatory = isMandatory,
                    Description = description
                });
            }
        }
    }

    private static async Task<Dictionary<string, Category>> SeedCategoriesAsync(
        TechWiseDbContext context,
        CancellationToken cancellationToken)    {
        var definitions = new (string Code, string Name, int Order)[]
        {
            ("laptops", "Laptops", 1),
            ("smartphones", "Smartphones", 2),
            ("headphones", "Headphones", 3),
            ("monitors", "Monitors", 4),
            ("washing_machines", "Washing Machines", 5),
            ("clothing", "Clothing", 6),
            ("tablets", "Tablets", 7),
            ("furniture", "Furniture", 8),
            ("beauty", "Beauty & Personal Care", 9)
        };

        var existing = await context.Categories
            .ToDictionaryAsync(category => category.CategoryCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        foreach (var (code, name, order) in definitions)
        {
            if (existing.ContainsKey(code))
            {
                continue;
            }

            var category = new Category { CategoryCode = code, Name = name, DisplayOrder = order };
            context.Categories.Add(category);
            existing[code] = category;
        }

        return existing;
    }

    /// <summary>
    /// Filterable attribute definitions. Attribute codes are the stable contract used by the
    /// deterministic search parser (for example <c>ram_gb</c>, <c>gpu_tier</c>).
    /// </summary>
    private static async Task SeedAttributesAsync(
        TechWiseDbContext context,
        IReadOnlyDictionary<string, Category> categories,
        CancellationToken cancellationToken)
    {
        var definitions = new (string CategoryCode, string Code, string Name, string ValueType, string? Unit, bool Filterable)[]
        {
            ("laptops", "ram_gb", "Memory (RAM)", "number", "GB", true),
            ("laptops", "storage_gb", "Storage", "number", "GB", true),
            ("laptops", "gpu", "Graphics processor", "text", null, true),
            ("laptops", "gpu_tier", "Graphics tier", "number", null, true),
            ("laptops", "screen_inches", "Screen size", "number", "in", true),
            ("laptops", "resolution_width", "Horizontal resolution", "number", "px", true),
            ("laptops", "refresh_hz", "Refresh rate", "number", "Hz", true),
            ("laptops", "battery_wh", "Battery capacity", "number", "Wh", true),
            ("laptops", "weight_kg", "Weight", "number", "kg", true),
            ("laptops", "processor", "Processor", "text", null, true),

            ("smartphones", "ram_gb", "Memory (RAM)", "number", "GB", true),
            ("smartphones", "storage_gb", "Storage", "number", "GB", true),
            ("smartphones", "screen_inches", "Screen size", "number", "in", true),
            ("smartphones", "battery_mah", "Battery capacity", "number", "mAh", true),
            ("smartphones", "main_camera_mp", "Main camera", "number", "MP", true),

            ("headphones", "driver_mm", "Driver size", "number", "mm", false),
            ("headphones", "battery_hours", "Battery life", "number", "h", true),
            ("headphones", "noise_cancelling", "Active noise cancelling", "boolean", null, true),

            ("monitors", "screen_inches", "Screen size", "number", "in", true),
            ("monitors", "resolution_width", "Horizontal resolution", "number", "px", true),
            ("monitors", "refresh_hz", "Refresh rate", "number", "Hz", true),

            // ---- Washing machines ----
            ("washing_machines", "capacity_kg", "Load capacity", "number", "kg", true),
            ("washing_machines", "spin_speed_rpm", "Spin speed", "number", "rpm", true),
            ("washing_machines", "wash_cycle_minutes", "Wash cycle duration", "number", "min", true),
            ("washing_machines", "noise_db", "Noise level", "number", "dB", true),
            ("washing_machines", "energy_class", "Energy class", "text", null, false),
            ("washing_machines", "water_consumption_l", "Water consumption per cycle", "number", "L", false),
            ("washing_machines", "wifi_enabled", "Wi-Fi connectivity", "boolean", null, false),
            ("washing_machines", "steam_wash", "Steam wash programme", "boolean", null, false),
            ("washing_machines", "motor_type", "Motor type", "text", null, false),
            ("washing_machines", "dimensions_cm", "Dimensions", "text", "cm", false),
            ("washing_machines", "warranty_months", "Warranty", "number", "months", true),
            ("washing_machines", "mobile_app", "Mobile app control", "boolean", null, false),

            // ---- Clothing ----
            ("clothing", "material", "Material", "text", null, false),
            ("clothing", "size", "Size", "text", null, false),
            ("clothing", "weight_grams", "Fabric weight", "number", "g/m²", true),
            ("clothing", "gender", "Gender", "text", null, false),
            ("clothing", "season", "Season", "text", null, false),
            ("clothing", "color", "Color", "text", null, false),
            ("clothing", "care_instructions", "Care instructions", "text", null, false),

            ("tablets", "screen_inches", "Screen size", "number", "in", true),
            ("tablets", "ram_gb", "Memory (RAM)", "number", "GB", true),
            ("tablets", "storage_gb", "Storage", "number", "GB", true),
            ("tablets", "battery_mah", "Battery capacity", "number", "mAh", true),
            ("tablets", "weight_g", "Weight", "number", "g", true),

            ("furniture", "width_cm", "Width", "number", "cm", true),
            ("furniture", "depth_cm", "Depth", "number", "cm", true),
            ("furniture", "height_cm", "Height", "number", "cm", true),
            ("furniture", "material", "Material", "text", null, false),
            ("furniture", "weight_capacity_kg", "Weight capacity", "number", "kg", true),
            ("furniture", "assembly_required", "Assembly required", "boolean", null, false),

            ("beauty", "volume_ml", "Volume", "number", "ml", true),
            ("beauty", "skin_type", "Skin type", "text", null, false),
            ("beauty", "fragrance_free", "Fragrance free", "boolean", null, false),
            ("beauty", "spf", "SPF", "number", null, true),
            ("beauty", "cruelty_free", "Cruelty free", "boolean", null, false)
        };

        var existing = await context.AttributeDefinitions
            .Select(attribute => new { attribute.PrimaryCategoryId, attribute.AttributeCode })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var keys = existing.Select(item => (item.PrimaryCategoryId, item.AttributeCode)).ToHashSet();

        foreach (var (categoryCode, code, name, valueType, unit, filterable) in definitions)
        {
            if (!categories.TryGetValue(categoryCode, out var category))
            {
                continue;
            }

            if (keys.Contains((category.CategoryId, code)))
            {
                continue;
            }

            context.AttributeDefinitions.Add(new AttributeDefinition
            {
                PrimaryCategoryId = category.CategoryId,
                AttributeCode = code,
                DisplayName = name,
                ValueTypeCode = valueType,
                UnitCode = unit,
                IsFilterable = filterable,
                IsComparable = true
            });
        }
    }

    /// <summary>
    /// The default scoring rule. The formula and weights are an implementation decision recorded in
    /// <c>docs/DATABASE_IMPLEMENTATION.md</c>; the project specification leaves the exact weights
    /// open (UD-10) and requires only that the result be deterministic and explainable.
    /// </summary>
    private static async Task SeedDecisionCriteriaAsync(
        TechWiseDbContext context,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var criteria = new (string Code, string Name, string Direction, int Order, decimal Weight)[]
        {
            ("performance", "Performance", "higher_is_better", 1, 0.30m),
            ("price", "Price", "lower_is_better", 2, 0.25m),
            ("battery", "Battery life", "higher_is_better", 3, 0.15m),
            ("portability", "Portability", "higher_is_better", 4, 0.10m),
            ("display", "Display quality", "higher_is_better", 5, 0.10m),
            ("value", "Value for money", "higher_is_better", 6, 0.10m)
        };

        var existingCriteria = await context.DecisionCriteria
            .ToDictionaryAsync(criterion => criterion.CriterionCode, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        foreach (var (code, name, direction, order, _) in criteria)
        {
            if (existingCriteria.ContainsKey(code))
            {
                continue;
            }

            var criterion = new DecisionCriterion
            {
                CriterionCode = code,
                DisplayName = name,
                DirectionCode = direction,
                DisplayOrder = order,
                Description = $"Deterministic {name.ToLowerInvariant()} criterion."
            };

            context.DecisionCriteria.Add(criterion);
            existingCriteria[code] = criterion;
        }

        var rule = await context.ScoringRules
            .FirstOrDefaultAsync(item => item.RuleCode == "techwise.default", cancellationToken)
            .ConfigureAwait(false);

        if (rule is null)
        {
            rule = new ScoringRule
            {
                RuleCode = "techwise.default",
                DisplayName = "TechWise default decision rule",
                Description = "Transparent weighted-sum scoring over normalised deterministic criteria."
            };

            context.ScoringRules.Add(rule);
        }

        var version = await context.RuleVersions
            .FirstOrDefaultAsync(
                item => item.ScoringRuleId == rule.ScoringRuleId && item.VersionLabel == "1.0",
                cancellationToken)
            .ConfigureAwait(false);

        if (version is null)
        {
            version = new RuleVersion
            {
                ScoringRuleId = rule.ScoringRuleId,
                VersionLabel = "1.0",
                IsActive = true,
                CreatedAt = now,
                FormulaDescription =
                    "score = Σ (normalisedValue × weight) / Σ weight, where normalisedValue is "
                    + "min-max normalised across the candidate set in [0,1]. lower_is_better criteria "
                    + "are inverted. Ties break on lower price, then on candidate order."
            };

            context.RuleVersions.Add(version);

            foreach (var (code, _, _, _, weight) in criteria)
            {
                if (existingCriteria.TryGetValue(code, out var criterion))
                {
                    context.CriterionWeights.Add(new CriterionWeight
                    {
                        RuleVersionId = version.RuleVersionId,
                        DecisionCriterionId = criterion.DecisionCriterionId,
                        Weight = weight
                    });
                }
            }
        }
    }
}
