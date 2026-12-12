using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Catalog;

/// <summary>
/// Pure Best-deal rules, kept separate from EF so each exclusion case can be tested directly.
/// </summary>
public static class OfferComparisonRules
{
    public const string Rule =
        "Other suppliers only · same variant, condition, and currency · available · strictly cheaper · cheapest first.";

    /// <summary>
    /// The reference offer is the selected one when supplied, otherwise the cheapest available
    /// offer, otherwise the cheapest recorded offer. A selected offer must belong to the product.
    /// </summary>
    public static ProductOffer? SelectReference(
        IReadOnlyList<ProductOffer> offers,
        Guid? selectedOfferId)
    {
        ArgumentNullException.ThrowIfNull(offers);

        if (selectedOfferId is { } id)
        {
            return offers.FirstOrDefault(offer => offer.ProductOfferId == id)
                ?? throw new ArgumentException(
                    "The selected offer does not belong to this product.",
                    nameof(selectedOfferId));
        }

        return offers.FirstOrDefault(offer => offer.AvailabilityCode == OfferAvailabilityCodes.Available)
            ?? offers.FirstOrDefault();
    }

    /// <summary>
    /// Only an available offer from another supplier, with the same variant, condition, and
    /// currency, priced strictly below the reference, qualifies. Equal prices are excluded.
    /// </summary>
    public static IReadOnlyList<ProductOffer> Qualify(
        IEnumerable<ProductOffer> offers,
        ProductOffer reference)
    {
        ArgumentNullException.ThrowIfNull(offers);
        ArgumentNullException.ThrowIfNull(reference);

        return offers
            .Where(offer => offer.IsAvailable()
                            && offer.SupplierId != reference.SupplierId
                            && string.Equals(offer.VariantKey, reference.VariantKey, StringComparison.Ordinal)
                            && string.Equals(offer.ConditionCode, reference.ConditionCode, StringComparison.Ordinal)
                            && string.Equals(offer.CurrencyCode, reference.CurrencyCode, StringComparison.Ordinal)
                            && offer.NativePrice < reference.NativePrice)
            .OrderBy(offer => offer.NativePrice)
            .ThenByDescending(offer => offer.ObservedAt)
            .ToList();
    }

    public static string ShippingBasis(IReadOnlyList<ProductOffer> relevant)
    {
        ArgumentNullException.ThrowIfNull(relevant);

        var known = relevant.Count(offer => offer.ShippingAmount is not null);

        return known switch
        {
            0 => "Item price before shipping. Shipping is not recorded for these offers.",
            var count when count == relevant.Count => "Prices include the recorded shipping amount.",
            _ => "Shipping is recorded for some offers only. Compare item prices before shipping unless a shipping amount is shown."
        };
    }

    public static string EmptyReason(ProductOffer? reference, int qualifyingCount)
    {
        if (reference is null)
        {
            return "No supplier offer is recorded for this product.";
        }

        if (qualifyingCount > 0)
        {
            return string.Empty;
        }

        var condition = reference.ConditionCode == OfferConditionCodes.Unknown
            ? string.Empty
            : $" {reference.ConditionCode.ToLowerInvariant()}";

        return $"No other supplier has an available{condition} offer for the same variant below {reference.NativePrice:0.00} {reference.CurrencyCode}.";
    }
}

file static class ProductOfferExtensions
{
    public static bool IsAvailable(this ProductOffer offer) =>
        offer.AvailabilityCode == OfferAvailabilityCodes.Available;
}
