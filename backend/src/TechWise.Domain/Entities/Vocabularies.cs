namespace TechWise.Domain.Entities;

/// <summary>
/// Controlled vocabularies from the logical database design (CV-01…CV-15). Codes are stored as
/// short strings so the database preserves the documented vocabulary instead of an undocumented
/// numeric enum, and so a code can be read without joining a lookup table.
/// </summary>
public static class AccountStatusCodes
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string Closed = "Closed";

    public static IReadOnlyList<string> All { get; } = [Active, Suspended, Closed];
}

public static class ListingStatusCodes
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string InReview = "InReview";
    public const string Eligible = "Eligible";
    public const string Active = "Active";
    public const string Reserved = "Reserved";
    public const string Sold = "Sold";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";

    /// <summary>The nine permitted listing states (implementation/02 §3, Domain 6).</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Draft, Submitted, InReview, Eligible, Active, Reserved, Sold, Rejected, Withdrawn
    ];

    /// <summary>States in which a listing is publicly visible and live.</summary>
    public static IReadOnlyList<string> Live { get; } = [Active, Reserved];
}

public static class OwnershipPeriodStatusCodes
{
    public const string Active = "Active";
    public const string Closed = "Closed";

    public static IReadOnlyList<string> All { get; } = [Active, Closed];
}

public static class TransferStatusCodes
{
    public const string Initiated = "Initiated";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Disputed = "Disputed";

    public static IReadOnlyList<string> All { get; } = [Initiated, Completed, Cancelled, Disputed];
}

public static class CompatibilityOutcomeCodes
{
    public const string Compatible = "Compatible";
    public const string Incompatible = "Incompatible";
    public const string Conditional = "Conditional";

    /// <summary>
    /// Only three stored outcomes. <c>Unknown</c> is never stored as a row: the absence of an
    /// assertion means Unknown (OD-08, BR-13, LP-09).
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [Compatible, Incompatible, Conditional];
}

public static class EligibilityOutcomeCodes
{
    public const string Unknown = "Unknown";
    public const string UnderReview = "UnderReview";
    public const string Eligible = "Eligible";
    public const string Ineligible = "Ineligible";
    public const string Incomplete = "Incomplete";

    public static IReadOnlyList<string> All { get; } = [Unknown, UnderReview, Eligible, Ineligible, Incomplete];
}

public static class EvidenceAssessmentOutcomeCodes
{
    public const string Accepted = "Accepted";
    public const string PartiallyAccepted = "PartiallyAccepted";
    public const string Rejected = "Rejected";
    public const string Insufficient = "Insufficient";

    public static IReadOnlyList<string> All { get; } = [Accepted, PartiallyAccepted, Rejected, Insufficient];
}

/// <summary>Condition scale CV-04 (BR-16).</summary>
public static class ConditionGradeCodes
{
    public const string Excellent = "Excellent";
    public const string VeryGood = "VeryGood";
    public const string Good = "Good";
    public const string Fair = "Fair";
    public const string Poor = "Poor";
    public const string NotAssessed = "NotAssessed";
    public const string Unknown = "Unknown";

    public static IReadOnlyList<string> All { get; } =
    [
        Excellent, VeryGood, Good, Fair, Poor, NotAssessed, Unknown
    ];

    /// <summary>Numeric grade for comparison, or <c>null</c> when the condition is not a grade.</summary>
    public static int? ToScore(string? code) => code switch
    {
        Excellent => 5,
        VeryGood => 4,
        Good => 3,
        Fair => 2,
        Poor => 1,
        _ => null
    };
}

/// <summary>Condition vocabulary used by observed supplier offers.</summary>
public static class OfferConditionCodes
{
    public const string New = "New";
    public const string Used = "Used";
    public const string Refurbished = "Refurbished";
    public const string Unknown = "Unknown";

    public static IReadOnlyList<string> All { get; } = [New, Used, Refurbished, Unknown];
}

/// <summary>Availability vocabulary for observed supplier offers.</summary>
public static class OfferAvailabilityCodes
{
    public const string Available = "Available";
    public const string Unavailable = "Unavailable";
    public const string Unknown = "Unknown";

    public static IReadOnlyList<string> All { get; } = [Available, Unavailable, Unknown];
}

public static class ProductSourceTypeCodes
{
    public const string Manufacturer = "Manufacturer";
    public const string IndependentLaboratory = "IndependentLaboratory";
    public const string PlatformInspection = "PlatformInspection";
    public const string Reviewer = "Reviewer";
    public const string UserReported = "UserReported";
    public const string AiGenerated = "AiGenerated";
    public const string DemoDataset = "DemoDataset";

    /// <summary>Published by a retailer's public product page (not the manufacturer, not TechWise).</summary>
    public const string Retailer = "Retailer";

    public static IReadOnlyList<string> All { get; } =
    [
        Manufacturer, IndependentLaboratory, PlatformInspection, Reviewer, UserReported, AiGenerated, DemoDataset, Retailer
    ];
}

public static class ProducerTypeCodes
{
    public const string Manufacturer = "Manufacturer";
    public const string Laboratory = "Laboratory";
    public const string Telemetry = "Telemetry";
    public const string Reviewer = "Reviewer";
    public const string UserReported = "UserReported";
    public const string AiGenerated = "AiGenerated";

    /// <summary>Produced by deterministic backend logic (for example a scoring summary).</summary>
    public const string Deterministic = "Deterministic";
    public const string Unknown = "Unknown";

    /// <summary>Published by a retailer's product page (specification table or listing copy).</summary>
    public const string Retailer = "Retailer";

    public static IReadOnlyList<string> All { get; } =
    [
        Manufacturer, Laboratory, Telemetry, Reviewer, UserReported, AiGenerated, Deterministic, Unknown, Retailer
    ];
}

public static class VerificationStatusCodes
{
    public const string Unverified = "Unverified";
    public const string SourceAttributed = "SourceAttributed";
    public const string PlatformVerified = "PlatformVerified";
    public const string Disputed = "Disputed";

    public static IReadOnlyList<string> All { get; } =
    [
        Unverified, SourceAttributed, PlatformVerified, Disputed
    ];
}

public static class ConfidenceLevelCodes
{
    public const string High = "High";
    public const string Medium = "Medium";
    public const string Low = "Low";
    public const string Unknown = "Unknown";

    public static IReadOnlyList<string> All { get; } = [High, Medium, Low, Unknown];
}

/// <summary>Order lifecycle states. Payment success is never inferred from the client.</summary>
public static class OrderStatusCodes
{
    public const string PendingPayment = "PendingPayment";
    public const string Confirmed = "Confirmed";
    public const string Paid = "Paid";
    public const string Cancelled = "Cancelled";
    public const string PaymentFailed = "PaymentFailed";

    public static IReadOnlyList<string> All { get; } =
    [
        PendingPayment, Confirmed, Paid, Cancelled, PaymentFailed
    ];

    /// <summary>States that permit ownership to be created or released.</summary>
    public static IReadOnlyList<string> Fulfillable { get; } = [Paid, Confirmed];
}

/// <summary>Payment methods exposed by the commerce layer.</summary>
public static class PaymentMethodCodes
{
    public const string Online = "Online";
    public const string CashOnDelivery = "CashOnDelivery";

    public static IReadOnlyList<string> All { get; } = [Online, CashOnDelivery];
}

/// <summary>Payment attempt states returned by the configured provider adapter.</summary>
public static class PaymentStatusCodes
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    public static IReadOnlyList<string> All { get; } =
    [
        Pending, Processing, Succeeded, Failed, Cancelled
    ];
}

/// <summary>Demo outcomes accepted only by the configured mock provider outside production.</summary>
public static class SimulatedPaymentOutcomeCodes
{
    public const string Success = "success";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";

    public static IReadOnlyList<string> All { get; } = [Success, Failed, Cancelled];
}

public static class PriceRecordTypeCodes
{
    public const string Asking = "Asking";
    public const string MarketReference = "MarketReference";
    public const string Historical = "Historical";

    public static IReadOnlyList<string> All { get; } = [Asking, MarketReference, Historical];
}

/// <summary>
/// How a product asset entered the owner's custody. Only a platform acquisition is eligible for the
/// second-life marketplace; the legacy value is retained because purchases recorded before the
/// vocabulary was centralised are still genuine platform purchases.
/// </summary>
public static class AcquisitionChannelCodes
{
    public const string Platform = "PlatformAcquisition";

    /// <summary>Historical label written by checkout before AC-01; treated as platform origin.</summary>
    public const string LegacyDirectPurchase = "TechWiseDirectPurchase";

    /// <summary>
    /// A product the user declared they already own. This is not a platform purchase and must never
    /// satisfy the platform-origin rule for resale eligibility.
    /// </summary>
    public const string SelfRegistered = "SelfRegistered";

    public static IReadOnlyList<string> PlatformOrigin { get; } =
    [
        Platform, LegacyDirectPurchase
    ];
}

public static class EvidenceTypeCodes
{
    public const string Receipt = "Receipt";
    public const string SerialPhoto = "SerialPhoto";
    public const string DevicePhoto = "DevicePhoto";
    public const string ItemPhoto = "ItemPhoto";
    public const string DiagnosticReport = "DiagnosticReport";
    public const string OwnershipDocument = "OwnershipDocument";
    public const string ExpiryOrBatch = "ExpiryOrBatch";
    public const string EditionOrFormat = "EditionOrFormat";
    public const string Other = "Other";

    public static IReadOnlyList<string> All { get; } =
    [
        Receipt, SerialPhoto, DevicePhoto, ItemPhoto, DiagnosticReport, OwnershipDocument,
        ExpiryOrBatch, EditionOrFormat, Other
    ];
}

/// <summary>
/// Declared packaging state for a listing. Consumption-sensitive categories (for example cosmetics)
/// accept resale only when the item is still unopened.
/// </summary>
public static class SealConditionCodes
{
    public const string NotApplicable = "NotApplicable";
    public const string Unopened = "Unopened";
    public const string Opened = "Opened";

    public static IReadOnlyList<string> All { get; } = [NotApplicable, Unopened, Opened];
}

public static class EvidencePurposeCodes
{
    public const string ListingEligibility = "ListingEligibility";
    public const string OwnershipValidation = "OwnershipValidation";
    public const string ConditionClaim = "ConditionClaim";
    public const string ProductFact = "ProductFact";

    public static IReadOnlyList<string> All { get; } =
    [
        ListingEligibility, OwnershipValidation, ConditionClaim, ProductFact
    ];
}

public static class ProductStatusCodeCodes
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Retired = "Retired";

    public static IReadOnlyList<string> All { get; } = [Draft, Published, Retired];
}

public static class AssetStatusCodeCodes
{
    public const string Registered = "Registered";
    public const string InCustody = "InCustody";
    public const string Blocked = "Blocked";
    public const string Retired = "Retired";

    public static IReadOnlyList<string> All { get; } = [Registered, InCustody, Blocked, Retired];
}

public static class DecisionRecommendationCodes
{
    public const string Buy = "Buy";
    public const string Upgrade = "Upgrade";
    public const string Resell = "Resell";
    public const string Retain = "Retain";

    public static IReadOnlyList<string> All { get; } = [Buy, Upgrade, Resell, Retain];
}

/// <summary>
/// Value types an <see cref="AttributeDefinition"/> may declare. <c>Enum</c> is recognised even
/// though the earliest seed used <c>text</c> for enum-like attributes, because allowed values were
/// already stored in <see cref="AttributeAllowedValue"/>.
/// </summary>
public static class AttributeValueTypeCodes
{
    public const string Text = "text";
    public const string Number = "number";
    public const string Boolean = "boolean";
    public const string Enum = "enum";

    public static IReadOnlyList<string> All { get; } = [Text, Number, Boolean, Enum];

    public static string Normalise(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        Number => Number,
        Boolean => Boolean,
        Enum => Enum,
        _ => Text
    };
}

/// <summary>
/// Presentation types for a browse facet. These are hints for the UI; filtering always validates the
/// submitted value against the attribute's value type and recorded facts.
/// </summary>
public static class AttributeFacetTypeCodes
{
    public const string Range = "Range";
    public const string MultiSelect = "MultiSelect";
    public const string Toggle = "Toggle";
    public const string None = "None";

    public static IReadOnlyList<string> All { get; } = [Range, MultiSelect, Toggle, None];

    /// <summary>Derives the safe default facet type from the declared value type.</summary>
    public static string FromValueType(string? valueTypeCode, bool isFilterable = true)
    {
        if (!isFilterable)
        {
            return None;
        }

        return AttributeValueTypeCodes.Normalise(valueTypeCode) switch
        {
            AttributeValueTypeCodes.Number => Range,
            AttributeValueTypeCodes.Boolean => Toggle,
            AttributeValueTypeCodes.Enum => MultiSelect,
            _ => MultiSelect
        };
    }
}

/// <summary>
/// Declared category capabilities. They are explicit rather than inferred from product facts, so a
/// category can say "this question does not apply" instead of reporting a misleading Unknown.
/// </summary>
public static class CategoryCapabilityDefaults
{
    /// <summary>Categories whose products can have accessories or interoperation assertions.</summary>
    private static readonly HashSet<string> CompatibilityCategories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "laptops", "smartphones", "headphones", "monitors", "tablets"
        };

    /// <summary>Durable goods whose physical condition can be graded in the second-life market.</summary>
    private static readonly HashSet<string> GradeableCategories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "laptops", "smartphones", "headphones", "monitors", "tablets",
            "washing_machines", "clothing", "furniture"
        };

    /// <summary>Products that carry a manufacturer serial number worth capturing as evidence.</summary>
    private static readonly HashSet<string> SerialEvidenceCategories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "laptops", "smartphones", "headphones", "monitors", "tablets", "washing_machines"
        };

    public static bool SupportsCompatibility(string? categoryCode) =>
        categoryCode is not null && CompatibilityCategories.Contains(categoryCode);

    public static bool SupportsConditionGrading(string? categoryCode) =>
        categoryCode is not null && GradeableCategories.Contains(categoryCode);

    public static bool SupportsSerialEvidence(string? categoryCode) =>
        categoryCode is not null && SerialEvidenceCategories.Contains(categoryCode);

    /// <summary>Only consumable cosmetics currently declare an expiry or shelf life.</summary>
    public static bool SupportsExpiryOrShelfLife(string? categoryCode) =>
        string.Equals(categoryCode, "beauty", StringComparison.OrdinalIgnoreCase);

    /// <summary>Books carry an edition/format that a resale listing must state.</summary>
    public static bool SupportsEditionOrFormat(string? categoryCode) =>
        string.Equals(categoryCode, "books", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Resale is a declared capability. Every live catalogue category currently allows it; a
    /// category can opt out without inventing a product-level exception.
    /// </summary>
    public static bool SupportsResale(string? categoryCode) =>
        !string.IsNullOrWhiteSpace(categoryCode);
}
