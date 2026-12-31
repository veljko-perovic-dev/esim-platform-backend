using System.Text.Json;
using Mollie.Api.Client.Abstract;
using Mollie.Api.Models.Payment;
using Project.Application.Interfaces;
using Project.Domain.Events.Payments;
using Project.Domain.Services;

namespace Project.MollieIntegration.Services;

/// <summary>
/// Handles the message that Mollie sends when a payment changes.
/// The message has only the id of the payment, so everything else is read from Mollie.
/// </summary>
public class MollieWebhookService(
    IPaymentClient paymentClient,
    IPaymentEventsPublisher eventsPublisher,
    ILoggingService logger)
{
    public async Task HandleAsync(string paymentId, CancellationToken cancellationToken)
    {
        // The address is public and anyone can send any id to it. Only the answer from Mollie counts.
        var payment = await paymentClient.GetPaymentAsync(paymentId, cancellationToken: cancellationToken);

        if (payment.Status != PaymentStatus.Paid)
        {
            logger.Info("Payment is not paid", new { PaymentId = paymentId, payment.Status });
            return;
        }

        await eventsPublisher.PublishPaymentSucceededAsync(
            new PaymentSucceededEvent
            {
                Gateway = "Mollie",
                PaymentId = payment.Id,
                EventType = "payment.paid",
                Purpose = ReadPurpose(payment.Metadata),
                MetadataJson = payment.Metadata ?? "{}"
            },
            cancellationToken);
    }

    private static string? ReadPurpose(string? metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata))
        {
            return null;
        }

        using var document = JsonDocument.Parse(metadata);

        return document.RootElement.TryGetProperty("purpose", out var purpose)
            ? purpose.GetString()
            : null;
    }
}
