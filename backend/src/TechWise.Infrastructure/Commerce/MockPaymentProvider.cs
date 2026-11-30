using Microsoft.Extensions.Configuration;
using TechWise.Application.Commerce;
using TechWise.Domain.Entities;

namespace TechWise.Infrastructure.Commerce;

/// <summary>
/// Deterministic test adapter. It never touches card data and never claims real money moved.
/// A caller may request a simulated outcome only when
/// <c>Payment:Mock:AllowOutcomeOverride</c> is explicitly enabled (development/testing only).
/// </summary>
public sealed class MockPaymentProvider(IConfiguration configuration) : IPaymentProvider
{
    public string ProviderCode => "Mock";

    public Task<PaymentResult> InitiateAsync(
        PaymentInitiation request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (!PaymentMethodCodes.All.Contains(request.PaymentMethodCode, StringComparer.Ordinal))
        {
            return Task.FromResult(new PaymentResult(
                ProviderCode,
                PaymentStatusCodes.Failed,
                null,
                "The payment method is not supported."));
        }

        if (request.PaymentMethodCode == PaymentMethodCodes.CashOnDelivery)
        {
            return Task.FromResult(new PaymentResult(
                ProviderCode,
                PaymentStatusCodes.Pending,
                $"mock-cod-{request.OrderId:N}",
                null));
        }

        var allowOverride = string.Equals(
            configuration["Payment:Mock:AllowOutcomeOverride"],
            "true",
            StringComparison.OrdinalIgnoreCase);

        var outcome = allowOverride
            ? request.SimulatedOutcome
            : null;

        var status = outcome switch
        {
            SimulatedPaymentOutcomeCodes.Failed => PaymentStatusCodes.Failed,
            SimulatedPaymentOutcomeCodes.Cancelled => PaymentStatusCodes.Cancelled,
            _ => PaymentStatusCodes.Succeeded
        };

        return Task.FromResult(new PaymentResult(
            ProviderCode,
            status,
            $"mock-{request.OrderId:N}",
            status == PaymentStatusCodes.Failed
                ? "The mock payment provider rejected the payment. No money was charged."
                : null));
    }
}
