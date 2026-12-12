using TechWise.Domain.Entities;
using TechWise.Infrastructure.Catalog;

namespace TechWise.Api.Tests;

/// <summary>
/// Guards the Best-deal rule independently of the database. Each exclusion is a named case so a
/// future change cannot silently start comparing equal prices, other variants, or unavailable
/// offers.
/// </summary>
public sealed class OfferComparisonTests
{
    private static readonly Guid ProductId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid FirstSupplier = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid SecondSupplier = Guid.Parse("77777777-7777-7777-7777-777777777777");

    private static ProductOffer Offer(
        Guid supplierId,
        decimal price,
        string currency = "GBP",
        string variant = "SKU-1",
        string condition = OfferConditionCodes.New,
        string availability = OfferAvailabilityCodes.Available,
        decimal? shipping = null,
        DateTimeOffset? observed = null) =>
        new()
        {
            ProductId = ProductId,
            SupplierId = supplierId,
            SupplierOfferId = $"{supplierId:N}-{price}-{variant}-{condition}-{currency}",
            VariantKey = variant,
            ConditionCode = condition,
            NativePrice = price,
            CurrencyCode = currency,
            AvailabilityCode = availability,
            ShippingAmount = shipping,
            ObservedAt = observed ?? DateTimeOffset.Parse("2026-12-12T00:00:00Z")
        };

    [Fact]
    public void Cheaper_offer_from_another_supplier_qualifies()
    {
        var reference = Offer(FirstSupplier, 100m);
        var cheaper = Offer(SecondSupplier, 90m);

        var result = OfferComparisonRules.Qualify([reference, cheaper], reference);

        var match = Assert.Single(result);
        Assert.Equal(90m, match.NativePrice);
        Assert.Equal(10m, reference.NativePrice - match.NativePrice);
    }

    [Fact]
    public void Equal_price_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(SecondSupplier, 100m)],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Same_supplier_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(FirstSupplier, 80m)],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Wrong_currency_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(SecondSupplier, 80m, currency: "EGP")],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Wrong_variant_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(SecondSupplier, 80m, variant: "SKU-2")],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Wrong_condition_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(SecondSupplier, 80m, condition: OfferConditionCodes.Used)],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Unavailable_offer_is_excluded()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [reference, Offer(SecondSupplier, 80m, availability: OfferAvailabilityCodes.Unavailable)],
            reference);

        Assert.Empty(result);
    }

    [Fact]
    public void Qualifying_offers_are_cheapest_first()
    {
        var reference = Offer(FirstSupplier, 100m);

        var result = OfferComparisonRules.Qualify(
            [
                reference,
                Offer(SecondSupplier, 95m),
                Offer(Guid.Parse("88888888-8888-8888-8888-888888888888"), 85m)
            ],
            reference);

        Assert.Equal([85m, 95m], result.Select(offer => offer.NativePrice));
    }

    [Fact]
    public void Reference_defaults_to_cheapest_available_offer()
    {
        var unavailable = Offer(FirstSupplier, 70m, availability: OfferAvailabilityCodes.Unavailable);
        var available = Offer(SecondSupplier, 90m);

        var reference = OfferComparisonRules.SelectReference([unavailable, available], null);

        Assert.Same(available, reference);
    }

    [Fact]
    public void Selected_reference_must_belong_to_the_product()
    {
        var offer = Offer(FirstSupplier, 100m);

        Assert.Throws<ArgumentException>(() =>
            OfferComparisonRules.SelectReference([offer], Guid.NewGuid()));
        Assert.Same(offer, OfferComparisonRules.SelectReference([offer], offer.ProductOfferId));
    }

    [Fact]
    public void Shipping_basis_is_stated_per_observation()
    {
        var reference = Offer(FirstSupplier, 100m);

        Assert.Contains(
            "before shipping",
            OfferComparisonRules.ShippingBasis([reference]),
            StringComparison.Ordinal);

        Assert.Contains(
            "include",
            OfferComparisonRules.ShippingBasis([Offer(FirstSupplier, 100m, shipping: 5m)]),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_reason_names_the_comparison_guard()
    {
        var reference = Offer(FirstSupplier, 100m);

        var reason = OfferComparisonRules.EmptyReason(reference, 0);

        Assert.Contains("No other supplier", reason, StringComparison.Ordinal);
        Assert.Contains("100.00 GBP", reason, StringComparison.Ordinal);
        Assert.Equal(string.Empty, OfferComparisonRules.EmptyReason(reference, 1));
        Assert.Contains("No supplier offer", OfferComparisonRules.EmptyReason(null, 0), StringComparison.Ordinal);
    }
}
