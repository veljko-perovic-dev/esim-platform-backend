using System.Text.Json;
using Project.Application.Interfaces;
using Project.Application.Services.Provider;
using Project.Domain.Events.Payments;
using Project.Domain.Services;

namespace Project.WebAPI.Features.Payments.Orchestrators;

/// <summary>
/// Orders a new eSIM. The classes for top-ups and future orders look the same and call a different service.
/// </summary>
public class OrderPaymentOrchestrator(
    IProviderOrderService orderService,
    ILoggingService logger) : IPaymentPurposeOrchestrator
{
    public bool CanHandle(string? purpose)
    {
        return string.Equals(purpose, "order", StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> HandleAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        using var metadata = JsonDocument.Parse(paymentEvent.MetadataJson);

        if (!MetadataToOrderMapper.TryBuild(metadata.RootElement, out var order, out var reasonIfInvalid))
        {
            logger.Error("Order cannot be built from the payment", new { paymentEvent.PaymentId, Reason = reasonIfInvalid });
            return false;
        }

        // The service returns null when the provider refused the order or did not answer.
        var response = await orderService.SubmitOrderAsync(order, cancellationToken);
        return response is not null;
    }
}
