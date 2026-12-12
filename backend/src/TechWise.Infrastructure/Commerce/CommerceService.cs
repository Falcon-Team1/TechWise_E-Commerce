using Microsoft.EntityFrameworkCore;
using TechWise.Application.Commerce;
using TechWise.Application.Marketplace;
using TechWise.Domain.Entities;
using TechWise.Infrastructure.Persistence;

namespace TechWise.Infrastructure.Commerce;

/// <summary>
/// Server-authoritative cart and order processing. Payment state comes from the configured
/// <see cref="IPaymentProvider"/>; the browser can never declare an order paid or create ownership.
/// </summary>
public sealed class CommerceService(
    TechWiseDbContext context,
    IPaymentProvider paymentProvider,
    IMarketplaceService marketplace,
    TimeProvider timeProvider) : ICommerceService
{
    public async Task<CommerceCart> GetCartAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cart = await GetOrCreateCartAsync(userId, cancellationToken).ConfigureAwait(false);
        return await MapCartAsync(cart, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommerceCart> AddItemAsync(Guid userId, AddCartItemRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ProductId == Guid.Empty)
        {
            throw new ArgumentException("A product is required.", nameof(request));
        }

        if (request.Quantity < 1 || request.Quantity > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(request.Quantity), "Quantity must be between 1 and 20.");
        }

        var product = await context.Products.AsNoTracking()
            .FirstOrDefaultAsync(item => item.ProductId == request.ProductId && item.StatusCode == ProductStatusCodeCodes.Published, cancellationToken)
            .ConfigureAwait(false) ?? throw new KeyNotFoundException("The product does not exist or is not published.");

        ProductOffer? offer = null;

        if (request.OfferId is { } offerId)
        {
            offer = await context.ProductOffers.AsNoTracking()
                .Include(candidate => candidate.Supplier)
                .FirstOrDefaultAsync(
                    candidate => candidate.ProductOfferId == offerId && candidate.ProductId == product.ProductId,
                    cancellationToken)
                .ConfigureAwait(false)
                ?? throw new ArgumentException("The selected offer does not belong to this product.", nameof(request));

            if (!offer.IsPurchasableInternally)
            {
                throw new ArgumentException(
                    "This offer is supplied by an external retailer. Open the retailer's page instead of adding it to a TechWise cart.",
                    nameof(request));
            }

            if (offer.AvailabilityCode != OfferAvailabilityCodes.Available)
            {
                throw new ArgumentException("This offer is no longer available.", nameof(request));
            }
        }

        var cart = await GetOrCreateCartAsync(userId, cancellationToken).ConfigureAwait(false);
        var item = await context.CartItems.FirstOrDefaultAsync(entry => entry.CartId == cart.CartId && entry.ProductId == product.ProductId, cancellationToken).ConfigureAwait(false);
        if (item is null)
        {
            item = new CartItem
            {
                CartId = cart.CartId,
                ProductId = product.ProductId,
                Quantity = request.Quantity,
                ProductOfferId = offer?.ProductOfferId,
                UnitPrice = offer?.NativePrice ?? product.ReferencePrice ?? 0m,
                CurrencyCode = offer?.CurrencyCode ?? product.CurrencyCode
            };
            context.CartItems.Add(item);
        }
        else
        {
            item.Quantity = Math.Clamp(item.Quantity + request.Quantity, 1, 20);
            item.ProductOfferId = offer?.ProductOfferId;
            item.UnitPrice = offer?.NativePrice ?? product.ReferencePrice ?? 0m;
            item.CurrencyCode = offer?.CurrencyCode ?? product.CurrencyCode;
        }

        cart.UpdatedAt = timeProvider.GetUtcNow();
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await MapCartAsync(cart, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommerceCart> UpdateItemAsync(
        Guid userId,
        Guid productId,
        UpdateCartItemRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Quantity < 1 || request.Quantity > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(request.Quantity), "Quantity must be between 1 and 20.");
        }

        var cart = await GetOrCreateCartAsync(userId, cancellationToken).ConfigureAwait(false);
        var item = await context.CartItems
            .FirstOrDefaultAsync(entry => entry.CartId == cart.CartId && entry.ProductId == productId, cancellationToken)
            .ConfigureAwait(false) ?? throw new KeyNotFoundException("The product is not in the cart.");

        item.Quantity = request.Quantity;
        cart.UpdatedAt = timeProvider.GetUtcNow();
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await MapCartAsync(cart, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CommerceCart> RemoveItemAsync(Guid userId, Guid productId, CancellationToken cancellationToken = default)
    {
        var cart = await GetOrCreateCartAsync(userId, cancellationToken).ConfigureAwait(false);
        var item = await context.CartItems.FirstOrDefaultAsync(entry => entry.CartId == cart.CartId && entry.ProductId == productId, cancellationToken).ConfigureAwait(false);
        if (item is not null)
        {
            context.CartItems.Remove(item);
            cart.UpdatedAt = timeProvider.GetUtcNow();
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return await MapCartAsync(cart, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CheckoutResult> CheckoutAsync(
        Guid userId,
        CheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var idempotencyKey = ValidateIdempotencyKey(request.IdempotencyKey);
        ValidateCheckoutRequest(request);

        var replayed = await FindOrderAsync(userId, idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (replayed is not null)
        {
            return await MapResultAsync(replayed, userId, Replayed: true, cancellationToken).ConfigureAwait(false);
        }

        var cart = await context.Carts
            .Include(entry => entry.Items)
            .FirstOrDefaultAsync(entry => entry.UserId == userId && entry.StatusCode == "Active", cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("The cart is empty.");

        if (cart.Items.Count == 0)
        {
            throw new InvalidOperationException("The cart is empty.");
        }

        await RevalidateOffersAsync(cart.Items, cancellationToken).ConfigureAwait(false);

        var items = cart.Items
            .Select(item => new OrderLine(item.ProductId, item.UnitPrice, item.Quantity, item.CurrencyCode, item.ProductOfferId))
            .ToList();

        var currency = items.Select(item => item.CurrencyCode).Distinct().Single();

        return await CreateAndProcessOrderAsync(
            userId,
            idempotencyKey,
            request,
            items,
            currency,
            cart,
            resaleListingId: null,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CommerceOrder>> GetOrdersAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var orders = await context.Orders
            .AsNoTracking()
            .Include(order => order.PaymentAttempts)
            .Where(order => order.UserId == userId)
            .OrderByDescending(order => order.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var results = new List<CommerceOrder>(orders.Count);
        foreach (var order in orders)
        {
            results.Add((await MapResultAsync(order, userId, Replayed: true, cancellationToken).ConfigureAwait(false)).Order);
        }

        return results;
    }

    public async Task<CheckoutResult> CheckoutListingAsync(
        Guid userId,
        Guid listingId,
        CheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var idempotencyKey = ValidateIdempotencyKey(request.IdempotencyKey);
        ValidateCheckoutRequest(request);

        var replayed = await FindOrderAsync(userId, idempotencyKey, cancellationToken).ConfigureAwait(false);
        if (replayed is not null)
        {
            return await MapResultAsync(replayed, userId, Replayed: true, cancellationToken).ConfigureAwait(false);
        }

        var listing = await marketplace.GetCheckoutInfoAsync(listingId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The listing does not exist or is not available for purchase.");

        if (listing.SellerUserId == userId)
        {
            throw new InvalidOperationException("The seller cannot purchase their own listing.");
        }

        var items = new List<OrderLine>
        {
            new(listing.ProductId, listing.AskingPrice, 1, listing.CurrencyCode, null)
        };

        return await CreateAndProcessOrderAsync(
            userId,
            idempotencyKey,
            request,
            items,
            listing.CurrencyCode,
            cart: null,
            resaleListingId: listingId,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task<CheckoutResult> ConfirmDeliveryAsync(
        Guid userId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            var order = await context.Orders
                .Include(item => item.Items)
                .Include(item => item.PaymentAttempts)
                .FirstOrDefaultAsync(item => item.OrderId == orderId && item.UserId == userId, cancellationToken)
                .ConfigureAwait(false) ?? throw new KeyNotFoundException("The order was not found.");

            if (order.StatusCode == OrderStatusCodes.Paid)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return await MapResultAsync(order, userId, Replayed: true, cancellationToken).ConfigureAwait(false);
            }

            if (order.StatusCode != OrderStatusCodes.Confirmed ||
                order.PaymentMethodCode != PaymentMethodCodes.CashOnDelivery)
            {
                throw new InvalidOperationException("Only a confirmed cash-on-delivery order can be completed.");
            }

            var now = timeProvider.GetUtcNow();
            order.StatusCode = OrderStatusCodes.Paid;
            order.CompletedAt = now;

            var payment = order.PaymentAttempts.OrderByDescending(item => item.CreatedAt).FirstOrDefault();
            if (payment is not null && payment.StatusCode == PaymentStatusCodes.Pending)
            {
                payment.StatusCode = PaymentStatusCodes.Succeeded;
                payment.CompletedAt = now;
            }

            if (order.ResaleListingId is null)
            {
                await CreateOwnershipAsync(
                    order.OrderId,
                    userId,
                    order.Items.Select(item => new OrderLine(item.ProductId, item.UnitPrice, item.Quantity, order.CurrencyCode, item.ProductOfferId)).ToList(),
                    now,
                    cancellationToken).ConfigureAwait(false);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            var result = await MapResultAsync(order, userId, Replayed: false, cancellationToken).ConfigureAwait(false);

            if (order.ResaleListingId is { } listingId)
            {
                await marketplace.TransferOwnershipAsync(userId, listingId, order.OrderId, cancellationToken).ConfigureAwait(false);
                result = await MapResultAsync(order, userId, Replayed: false, cancellationToken).ConfigureAwait(false);
            }

            return result;
        }).ConfigureAwait(false);
    }

    private async Task<CheckoutResult> CreateAndProcessOrderAsync(
        Guid userId,
        string idempotencyKey,
        CheckoutRequest request,
        IReadOnlyList<OrderLine> items,
        string currency,
        Cart? cart,
        Guid? resaleListingId,
        CancellationToken cancellationToken)
    {
        var strategy = context.Database.CreateExecutionStrategy();

        try
        {
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

                var existing = await FindOrderAsync(userId, idempotencyKey, cancellationToken).ConfigureAwait(false);
                if (existing is not null)
                {
                    await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                    return await MapResultAsync(existing, userId, Replayed: true, cancellationToken).ConfigureAwait(false);
                }

                var now = timeProvider.GetUtcNow();
                var total = items.Sum(item => item.UnitPrice * item.Quantity);
                var order = new Order
                {
                    UserId = userId,
                    StatusCode = OrderStatusCodes.PendingPayment,
                    IdempotencyKey = idempotencyKey,
                    PaymentMethodCode = request.PaymentMethodCode,
                    DeliveryAddress = request.DeliveryAddress?.Trim(),
                    // Only the listing checkout route may set this; ordinary cart checkout always
                    // passes null so a client cannot name an unrelated listing.
                    ResaleListingId = resaleListingId,
                    TotalAmount = total,
                    CurrencyCode = currency,
                    CreatedAt = now
                };

                context.Orders.Add(order);
                foreach (var item in items)
                {
                    context.OrderItems.Add(new OrderItem
                    {
                        OrderId = order.OrderId,
                        ProductId = item.ProductId,
                        ProductOfferId = item.ProductOfferId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice
                    });
                }

                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                var paymentResult = await paymentProvider.InitiateAsync(
                    new PaymentInitiation(
                        order.OrderId,
                        total,
                        currency,
                        idempotencyKey,
                        request.PaymentMethodCode,
                        request.SimulatedOutcome),
                    cancellationToken).ConfigureAwait(false);

                var payment = new PaymentAttempt
                {
                    OrderId = order.OrderId,
                    ProviderCode = paymentResult.ProviderCode,
                    StatusCode = paymentResult.StatusCode,
                    Amount = total,
                    CurrencyCode = currency,
                    ProviderReference = paymentResult.ProviderReference,
                    FailureReason = paymentResult.FailureReason,
                    CreatedAt = now,
                    CompletedAt = paymentResult.StatusCode == PaymentStatusCodes.Pending ? null : now
                };
                context.PaymentAttempts.Add(payment);

                if (paymentResult.StatusCode == PaymentStatusCodes.Succeeded)
                {
                    order.StatusCode = OrderStatusCodes.Paid;
                    order.CompletedAt = now;

                    // A second-life order transfers the existing product asset; it must never create
                    // a second asset for the same physical device.
                    if (order.ResaleListingId is null)
                    {
                        await CreateOwnershipAsync(order.OrderId, userId, items, now, cancellationToken).ConfigureAwait(false);
                    }
                }
                else if (paymentResult.StatusCode == PaymentStatusCodes.Pending)
                {
                    order.StatusCode = OrderStatusCodes.Confirmed;
                }
                else if (paymentResult.StatusCode == PaymentStatusCodes.Cancelled)
                {
                    order.StatusCode = OrderStatusCodes.Cancelled;
                }
                else
                {
                    order.StatusCode = OrderStatusCodes.PaymentFailed;
                }

                if (cart is not null)
                {
                    context.CartItems.RemoveRange(cart.Items);
                }

                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

                // Ownership transfer is a separate backend operation gated on this paid order.
                return await MapResultAsync(order, userId, Replayed: false, cancellationToken).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // A concurrent request with the same idempotency key won the unique-index race.
            var existing = await FindOrderAsync(userId, idempotencyKey, cancellationToken).ConfigureAwait(false);
            if (existing is not null)
            {
                return await MapResultAsync(existing, userId, Replayed: true, cancellationToken).ConfigureAwait(false);
            }

            throw;
        }
    }

    private async Task RevalidateOffersAsync(
        IEnumerable<CartItem> items,
        CancellationToken cancellationToken)
    {
        var offerIds = items
            .Where(item => item.ProductOfferId is not null)
            .Select(item => item.ProductOfferId!.Value)
            .Distinct()
            .ToList();

        if (offerIds.Count == 0)
        {
            return;
        }

        var offers = await context.ProductOffers
            .AsNoTracking()
            .Include(offer => offer.Supplier)
            .Include(offer => offer.Product)
            .Where(offer => offerIds.Contains(offer.ProductOfferId))
            .ToDictionaryAsync(offer => offer.ProductOfferId, cancellationToken)
            .ConfigureAwait(false);

        foreach (var item in items.Where(item => item.ProductOfferId is not null))
        {
            if (!offers.TryGetValue(item.ProductOfferId!.Value, out var offer))
            {
                throw new InvalidOperationException(
                    "An offer in your cart is no longer recorded. Remove it and choose another offer.");
            }

            if (!offer.IsPurchasableInternally)
            {
                throw new InvalidOperationException(
                    "An offer in your cart is supplied by an external retailer. Remove it and open the retailer's page.");
            }

            if (offer.AvailabilityCode != OfferAvailabilityCodes.Available)
            {
                throw new InvalidOperationException(
                    $"The offer from {offer.Supplier?.DisplayName ?? "the supplier"} is no longer available. Remove it and choose another offer.");
            }

            if (offer.NativePrice != item.UnitPrice
                || !string.Equals(offer.CurrencyCode, item.CurrencyCode, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"The offer price for {offer.Product?.Name ?? "an item in your cart"} changed from {item.UnitPrice:0.00} {item.CurrencyCode} to {offer.NativePrice:0.00} {offer.CurrencyCode}. Remove it and review the new price before confirming.");
            }
        }
    }

    private async Task CreateOwnershipAsync(
        Guid orderId,
        Guid userId,
        IReadOnlyList<OrderLine> items,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var alreadyCreated = await context.Purchases
            .AnyAsync(purchase => purchase.ExternalOrderReference == orderId.ToString("N"), cancellationToken)
            .ConfigureAwait(false);

        if (alreadyCreated)
        {
            return;
        }

        foreach (var item in items)
        {
            for (var unit = 0; unit < item.Quantity; unit++)
            {
                var asset = new ProductAsset
                {
                    ProductId = item.ProductId,
                    StatusCode = AssetStatusCodeCodes.Registered,
                    FirstAcquiredAt = now,
                    RegisteredAt = now,
                    ConditionGradeCode = ConditionGradeCodes.Unknown
                };
                context.ProductAssets.Add(asset);

                var purchase = new Purchase
                {
                    ProductAssetId = asset.ProductAssetId,
                    PurchaserUserId = userId,
                    AcquisitionChannelCode = AcquisitionChannelCodes.Platform,
                    ExternalOrderReference = orderId.ToString("N"),
                    Amount = item.UnitPrice,
                    CurrencyCode = item.CurrencyCode,
                    PurchasedAt = now
                };
                context.Purchases.Add(purchase);

                context.OwnershipPeriods.Add(new OwnershipPeriod
                {
                    ProductAssetId = asset.ProductAssetId,
                    UserId = userId,
                    PeriodStartAt = now,
                    StatusCode = OwnershipPeriodStatusCodes.Active,
                    OriginatingPurchaseId = purchase.PurchaseId
                });
            }
        }
    }

    private async Task<CheckoutResult> MapResultAsync(
        Order order,
        Guid userId,
        bool Replayed,
        CancellationToken cancellationToken)
    {
        var payment = order.PaymentAttempts.Count > 0
            ? order.PaymentAttempts.OrderByDescending(item => item.CreatedAt).FirstOrDefault()
            : await context.PaymentAttempts
                .AsNoTracking()
                .Where(item => item.OrderId == order.OrderId)
                .OrderByDescending(item => item.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        var ownershipCreated = await context.Purchases
            .AnyAsync(item => item.ExternalOrderReference == order.OrderId.ToString("N"), cancellationToken)
            .ConfigureAwait(false);

        if (!ownershipCreated && order.ResaleListingId is { } listingId)
        {
            ownershipCreated = await context.OwnershipTransfers
                .AnyAsync(
                    transfer => transfer.ResaleListingId == listingId
                                && transfer.NewOwnerUserId == userId
                                && transfer.StatusCode == TransferStatusCodes.Completed,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        var orderItems = await context.OrderItems
            .AsNoTracking()
            .Include(item => item.Product)
            .Where(item => item.OrderId == order.OrderId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var offerIds = orderItems
            .Where(item => item.ProductOfferId is not null)
            .Select(item => item.ProductOfferId!.Value)
            .Distinct()
            .ToList();

        var offers = offerIds.Count == 0
            ? new Dictionary<Guid, ProductOffer>()
            : await context.ProductOffers
                .AsNoTracking()
                .Include(offer => offer.Supplier)
                .Where(offer => offerIds.Contains(offer.ProductOfferId))
                .ToDictionaryAsync(offer => offer.ProductOfferId, cancellationToken)
                .ConfigureAwait(false);

        var viewItems = orderItems.Select(item =>
        {
            var offer = item.ProductOfferId is { } offerId && offers.TryGetValue(offerId, out var found)
                ? found
                : null;

            return new CommerceCartItem(
                item.ProductId,
                item.Product?.Name ?? "Product",
                item.UnitPrice,
                order.CurrencyCode,
                item.Quantity,
                ProductOfferId: item.ProductOfferId,
                SupplierName: offer?.Supplier?.DisplayName);
        }).ToList();

        return new CheckoutResult(
            new CommerceOrder(
                order.OrderId,
                order.OrderId.ToString("N"),
                order.StatusCode,
                order.PaymentMethodCode,
                order.TotalAmount,
                order.CurrencyCode,
                order.CreatedAt,
                order.CompletedAt,
                order.DeliveryAddress,
                viewItems),
            payment is null
                ? new PaymentAttemptView(Guid.Empty, paymentProvider.ProviderCode, PaymentStatusCodes.Pending, order.TotalAmount, order.CurrencyCode, null, null)
                : new PaymentAttemptView(
                    payment.PaymentAttemptId,
                    payment.ProviderCode,
                    payment.StatusCode,
                    payment.Amount,
                    payment.CurrencyCode,
                    payment.ProviderReference,
                    payment.FailureReason),
            ownershipCreated,
            order.StatusCode == OrderStatusCodes.Confirmed,
            Replayed);
    }

    private async Task<Order?> FindOrderAsync(
        Guid userId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        await context.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.PaymentAttempts)
            .FirstOrDefaultAsync(
                order => order.UserId == userId && order.IdempotencyKey == idempotencyKey,
                cancellationToken)
            .ConfigureAwait(false);

    private static string ValidateIdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Trim().Length < 8 || key.Trim().Length > 128)
        {
            throw new ArgumentException("An idempotency key between 8 and 128 characters is required.", nameof(key));
        }

        return key.Trim();
    }

    private static void ValidateCheckoutRequest(CheckoutRequest request)
    {
        if (!PaymentMethodCodes.All.Contains(request.PaymentMethodCode, StringComparer.Ordinal))
        {
            throw new ArgumentException("The payment method is not supported.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.DeliveryAddress) || request.DeliveryAddress.Trim().Length < 10)
        {
            throw new ArgumentException("A delivery address is required.", nameof(request));
        }
    }

    private async Task<Cart> GetOrCreateCartAsync(Guid userId, CancellationToken cancellationToken)
    {
        var cart = await context.Carts
            .Include(entry => entry.Items)
            .FirstOrDefaultAsync(entry => entry.UserId == userId && entry.StatusCode == "Active", cancellationToken)
            .ConfigureAwait(false);

        if (cart is not null)
        {
            return cart;
        }

        var now = timeProvider.GetUtcNow();
        cart = new Cart { UserId = userId, StatusCode = "Active", CreatedAt = now, UpdatedAt = now };
        context.Carts.Add(cart);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return cart;
    }

    private async Task<CommerceCart> MapCartAsync(Cart cart, CancellationToken cancellationToken)
    {
        var items = await context.CartItems
            .AsNoTracking()
            .Include(item => item.Product!)
                .ThenInclude(product => product.Images)
            .Include(item => item.Product!)
                .ThenInclude(product => product.Category)
            .Include(item => item.Offer!)
                .ThenInclude(offer => offer.Supplier)
            .Where(item => item.CartId == cart.CartId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var currency = items.Select(item => item.CurrencyCode).Distinct().FirstOrDefault() ?? "EGP";
        var viewItems = items.Select(item => new CommerceCartItem(
            item.ProductId,
            item.Product?.Name ?? "Product",
            item.UnitPrice,
            item.CurrencyCode,
            item.Quantity,
            item.Product?.BrandReference ?? string.Empty,
            item.Product?.Category?.Name ?? string.Empty,
            item.Product?.Images
                .Where(image => !image.IsIllustrative && !string.IsNullOrWhiteSpace(image.ImageUrl))
                .OrderBy(image => image.DisplayOrder)
                .Select(image => image.ImageUrl)
                .FirstOrDefault(),
            item.ProductOfferId,
            item.Offer?.Supplier?.DisplayName)).ToList();

        return new CommerceCart(cart.CartId, viewItems, viewItems.Sum(item => item.UnitPrice * item.Quantity), currency);
    }

    private sealed record OrderLine(Guid ProductId, decimal UnitPrice, int Quantity, string CurrencyCode, Guid? ProductOfferId);
}
