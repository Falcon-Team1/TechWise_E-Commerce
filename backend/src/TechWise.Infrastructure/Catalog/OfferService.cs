using Microsoft.EntityFrameworkCore;
using TechWise.Application.Catalog;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Catalog;

/// <summary>
/// Reads observed supplier offers and applies the demo's Best-deal rule. The reference offer is
/// the currently selected offer (or the cheapest available one when nothing is selected). Only
/// available offers from other suppliers, for the same variant, condition, and currency, strictly
/// below the reference price qualify.
/// </summary>
public sealed class OfferService(TechWiseDbContext context) : IOfferService
{
    public const string Rule = OfferComparisonRules.Rule;

    public async Task<IReadOnlyList<ProductOfferView>> GetOffersAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        var product = await LoadProductNameAsync(productId, cancellationToken).ConfigureAwait(false);

        var offers = await context.ProductOffers
            .AsNoTracking()
            .Include(offer => offer.Supplier)
            .Where(offer => offer.ProductId == productId)
            .OrderBy(offer => offer.NativePrice)
            .ThenByDescending(offer => offer.ObservedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return offers.Select(offer => Map(product, offer)).ToList();
    }

    public async Task<ProductOfferComparison> CompareAsync(
        Guid productId,
        Guid? referenceOfferId = null,
        CancellationToken cancellationToken = default)
    {
        var product = await LoadProductNameAsync(productId, cancellationToken).ConfigureAwait(false);

        var offers = await context.ProductOffers
            .AsNoTracking()
            .Include(offer => offer.Supplier)
            .Where(offer => offer.ProductId == productId)
            .OrderBy(offer => offer.NativePrice)
            .ThenByDescending(offer => offer.ObservedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var reference = OfferComparisonRules.SelectReference(offers, referenceOfferId);

        if (reference is null)
        {
            return new ProductOfferComparison(
                productId,
                product,
                null,
                [],
                "Item price before shipping. Shipping is not recorded for any offer here.",
                OfferComparisonRules.EmptyReason(null, 0),
                Rule);
        }

        var qualifying = OfferComparisonRules.Qualify(offers, reference);
        var relevant = qualifying.Prepend(reference).ToList();
        var shippingBasis = OfferComparisonRules.ShippingBasis(relevant);
        var emptyReason = OfferComparisonRules.EmptyReason(reference, qualifying.Count);

        return new ProductOfferComparison(
            productId,
            product,
            Map(product, reference),
            qualifying.Select(offer => Map(product, offer)).ToList(),
            shippingBasis,
            emptyReason,
            Rule);
    }

    private async Task<string> LoadProductNameAsync(Guid productId, CancellationToken cancellationToken) =>
        await context.Products
            .AsNoTracking()
            .Where(product => product.ProductId == productId)
            .Select(product => product.Name)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
        ?? throw new KeyNotFoundException("The product does not exist.");

    private static ProductOfferView Map(string productName, ProductOffer offer) =>
        new(
            offer.ProductOfferId,
            offer.ProductId,
            productName,
            offer.VariantKey,
            offer.ConditionCode,
            offer.NativePrice,
            offer.CurrencyCode,
            offer.ShippingAmount,
            offer.AvailabilityCode,
            offer.IsPurchasableInternally,
            offer.SourceUrl,
            offer.ObservedAt,
            new SupplierSummary(
                offer.Supplier?.SupplierId ?? offer.SupplierId,
                offer.Supplier?.SupplierCode ?? "unknown",
                offer.Supplier?.DisplayName ?? "Unknown supplier",
                offer.Supplier?.IsInternal ?? false,
                offer.Supplier?.HomepageUrl));
}
