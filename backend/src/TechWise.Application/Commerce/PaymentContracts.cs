namespace TechWise.Application.Commerce;

/// <summary>
/// Payment request sent to the configured adapter. The request never contains card data.
/// <c>SimulatedOutcome</c> is honoured only by an explicitly configured test adapter; production
/// adapters must derive payment state from their own provider confirmation.
/// </summary>
public sealed record PaymentInitiation(
    Guid OrderId,
    decimal Amount,
    string CurrencyCode,
    string IdempotencyKey,
    string PaymentMethodCode,
    string? SimulatedOutcome = null);

public sealed record PaymentResult(
    string ProviderCode,
    string StatusCode,
    string? ProviderReference,
    string? FailureReason);

/// <summary>Provider-neutral payment boundary. Implementations live in Infrastructure.</summary>
public interface IPaymentProvider
{
    string ProviderCode { get; }

    Task<PaymentResult> InitiateAsync(
        PaymentInitiation request,
        CancellationToken cancellationToken = default);
}
