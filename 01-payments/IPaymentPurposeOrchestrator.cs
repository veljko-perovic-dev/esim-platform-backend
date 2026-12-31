using Project.Domain.Events.Payments;

namespace Project.WebAPI.Features.Payments.Orchestrators;

/// <summary>
/// One class for each thing a customer can buy: a new eSIM, a top-up or an order for a later date.
/// </summary>
public interface IPaymentPurposeOrchestrator
{
    bool CanHandle(string? purpose);

    /// <returns>true only if the provider confirmed the purchase.</returns>
    Task<bool> HandleAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken);
}
