using Hangfire;
using Project.Application.Interfaces;
using Project.Domain.Events.Payments;
using Project.Domain.Services;
using Project.WebAPI.Hangfire.Jobs.Payments;

namespace Project.WebAPI.Hangfire.Services;

/// <summary>
/// Saves the payment first and only then starts the job, so a repeated message from the gateway starts nothing.
/// </summary>
public class PaymentEventsPublisher(
    IBackgroundJobClient backgroundJobClient,
    IPaymentIdempotencyStore idempotencyStore,
    ILoggingService logger) : IPaymentEventsPublisher
{
    public async Task PublishPaymentSucceededAsync(
        PaymentSucceededEvent paymentEvent,
        CancellationToken cancellationToken = default)
    {
        var isNew = await idempotencyStore.TryInsertPendingAsync(paymentEvent, cancellationToken);

        if (!isNew)
        {
            logger.Info("Repeated payment event ignored", new { paymentEvent.Gateway, paymentEvent.PaymentId });
            return;
        }

        // The eSIM is ordered in the background. The gateway gets its answer right away and does not send the event again.
        backgroundJobClient.Enqueue<PaymentSucceededHandlerJob>(
            job => job.ExecuteAsync(paymentEvent, CancellationToken.None));
    }
}
