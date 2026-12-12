using TechWise.Domain.Entities;

namespace TechWise.Application.Commerce;

public sealed record CommerceCartItem(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    string CurrencyCode,
    int Quantity,
    string BrandName = "",
    string CategoryName = "",
    string? ImageUrl = null,
    Guid? ProductOfferId = null,
    string? SupplierName = null);
public sealed record CommerceCart(Guid CartId, IReadOnlyList<CommerceCartItem> Items, decimal TotalAmount, string CurrencyCode);
public sealed record CommerceOrder(
    Guid OrderId,
    string OrderReference,
    string StatusCode,
    string PaymentMethodCode,
    decimal TotalAmount,
    string CurrencyCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    string? DeliveryAddress,
    IReadOnlyList<CommerceCartItem> Items);
public sealed record PaymentAttemptView(Guid PaymentAttemptId, string ProviderCode, string StatusCode, decimal Amount, string CurrencyCode, string? ProviderReference, string? FailureReason);
public sealed record CheckoutResult(
    CommerceOrder Order,
    PaymentAttemptView Payment,
    bool OwnershipCreated,
    bool RequiresDeliveryConfirmation,
    bool Replayed);

public record AddCartItemRequest(Guid ProductId, int Quantity = 1, Guid? OfferId = null);

/// <summary>Sets the absolute quantity of an existing cart line (1–20).</summary>
public record UpdateCartItemRequest(int Quantity);

/// <summary>
/// Checkout is server-authoritative. The client supplies an idempotency key and a payment method;
/// it never supplies a final payment or ownership state. <c>SimulatedOutcome</c> is accepted only
/// by the configured mock adapter outside production.
/// <para>
/// The request deliberately has no resale listing field. A second-life order is created only by
/// <c>POST /commerce/listings/{listingId}/checkout</c>, where the backend derives the listing from
/// the route. Accepting a listing id in the ordinary checkout body allowed a cheap cart order to
/// transfer an unrelated listing.
/// </para>
/// </summary>
public record CheckoutRequest(
    string? IdempotencyKey = null,
    string PaymentMethodCode = PaymentMethodCodes.Online,
    string? DeliveryAddress = null,
    string? SimulatedOutcome = null);

public interface ICommerceService
{
    Task<CommerceCart> GetCartAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CommerceCart> AddItemAsync(Guid userId, AddCartItemRequest request, CancellationToken cancellationToken = default);
    Task<CommerceCart> RemoveItemAsync(Guid userId, Guid productId, CancellationToken cancellationToken = default);
    Task<CommerceCart> UpdateItemAsync(Guid userId, Guid productId, UpdateCartItemRequest request, CancellationToken cancellationToken = default);
    Task<CheckoutResult> CheckoutAsync(Guid userId, CheckoutRequest request, CancellationToken cancellationToken = default);

    /// <summary>Returns the buyer's own orders, newest first, including pending COD orders.</summary>
    Task<IReadOnlyList<CommerceOrder>> GetOrdersAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Checks out a published second-life listing through the same order/payment path.</summary>
    Task<CheckoutResult> CheckoutListingAsync(
        Guid userId,
        Guid listingId,
        CheckoutRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Backend confirmation that a COD order was delivered; only then is ownership created.</summary>
    Task<CheckoutResult> ConfirmDeliveryAsync(
        Guid userId,
        Guid orderId,
        CancellationToken cancellationToken = default);
}
