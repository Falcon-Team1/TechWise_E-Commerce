namespace TechWise.Application.Catalog;

/// <summary>A supplier that published an observed offer.</summary>
public sealed record SupplierSummary(
    Guid SupplierId,
    string SupplierCode,
    string DisplayName,
    bool IsInternal,
    string? HomepageUrl);

/// <summary>
/// One observed offer. The native price and currency are shown as recorded; nothing is converted.
/// </summary>
public sealed record ProductOfferView(
    Guid ProductOfferId,
    Guid ProductId,
    string ProductName,
    string VariantKey,
    string ConditionCode,
    decimal NativePrice,
    string CurrencyCode,
    decimal? ShippingAmount,
    string AvailabilityCode,
    bool IsPurchasableInternally,
    string SourceUrl,
    DateTimeOffset ObservedAt,
    SupplierSummary Supplier);

/// <summary>
/// The reference offer plus cheaper matching offers from other suppliers. The rule is visible to
/// the caller so the UI never has to invent its own comparison semantics.
/// </summary>
public sealed record ProductOfferComparison(
    Guid ProductId,
    string ProductName,
    ProductOfferView? ReferenceOffer,
    IReadOnlyList<ProductOfferView> QualifyingOffers,
    string ShippingBasis,
    string EmptyReason,
    string Rule);

/// <summary>
/// Supplier offer read model and Best-deal computation. Product identity stays in the catalogue;
/// this service only compares offers that are already recorded.
/// </summary>
public interface IOfferService
{
    Task<IReadOnlyList<ProductOfferView>> GetOffersAsync(
        Guid productId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Compares offers for one product. When <paramref name="referenceOfferId"/> is supplied it
    /// must belong to this product and be available; otherwise the cheapest available offer is the
    /// reference. Only available offers from other suppliers with the same variant, condition, and
    /// currency, priced strictly below the reference, qualify.
    /// </summary>
    Task<ProductOfferComparison> CompareAsync(
        Guid productId,
        Guid? referenceOfferId = null,
        CancellationToken cancellationToken = default);
}
