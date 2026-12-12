namespace TechWise.Domain.Entities;

/// <summary>
/// One piece of evidence a category requires before a second-life listing can be assessed as
/// eligible. Labels are reviewer-facing; the code is the stable contract.
/// </summary>
public sealed record MarketplaceEvidenceRequirement(
    string EvidenceTypeCode,
    string Label,
    bool IsMandatory);

/// <summary>
/// Category-driven marketplace rules. Everything here is derived from the declared
/// <see cref="Category"/> capabilities rather than from category-name conditionals in the service,
/// so a category can change its resale policy by changing its own record.
/// </summary>
public sealed record CategoryMarketplacePolicy(
    bool ResaleAllowed,
    bool RequiresSealedItem,
    bool RequiresConditionAssessment,
    IReadOnlyList<MarketplaceEvidenceRequirement> RequiredEvidence)
{
    public static CategoryMarketplacePolicy For(Category? category)
    {
        if (category is null)
        {
            // No category means no declared policy. Resale is refused rather than guessed.
            return new CategoryMarketplacePolicy(false, false, false, []);
        }

        var requirements = new List<MarketplaceEvidenceRequirement>
        {
            new(EvidenceTypeCodes.ItemPhoto, "Item photographs", true)
        };

        if (category.SupportsSerialEvidence)
        {
            requirements.Add(new MarketplaceEvidenceRequirement(
                EvidenceTypeCodes.SerialPhoto,
                "Serial number photograph",
                true));
        }

        if (category.SupportsExpiryOrShelfLife)
        {
            requirements.Add(new MarketplaceEvidenceRequirement(
                EvidenceTypeCodes.ExpiryOrBatch,
                "Expiry date or batch code",
                true));
        }

        if (category.SupportsEditionOrFormat)
        {
            requirements.Add(new MarketplaceEvidenceRequirement(
                EvidenceTypeCodes.EditionOrFormat,
                "Edition, ISBN, or format",
                true));
        }

        return new CategoryMarketplacePolicy(
            category.SupportsResale,
            category.SupportsExpiryOrShelfLife,
            category.SupportsConditionGrading,
            requirements);
    }
}
