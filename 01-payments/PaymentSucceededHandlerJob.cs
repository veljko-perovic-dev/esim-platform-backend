using Hangfire;
using Project.Application.Interfaces;
using Project.Domain.Entities.Payment;
using Project.Domain.Events.Payments;
using Project.Domain.Services;
using Project.Infrastructure.Hangfire.Services;
using Project.WebAPI.Features.Payments.Orchestrators;

namespace Project.WebAPI.Hangfire.Jobs.Payments;

/// <summary>
/// Gives the customer what they paid for. The job does not know what that is, it only finds the class that does.
/// </summary>
public class PaymentSucceededHandlerJob(
    IEnumerable<IPaymentPurposeOrchestrator> orchestrators,
    IJobMutexService jobMutexService,
    IPaymentIdempotencyStore idempotencyStore,
    ILoggingService logger)
{
    private static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(15);

    [Queue("payments")]
    public async Task ExecuteAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        await jobMutexService.ExecuteWithLockAsync(
            $"payment_succeeded:{paymentEvent.Gateway}:{paymentEvent.PaymentId}",
            LockDuration,
            ct => ProcessAsync(paymentEvent, ct),
            cancellationToken);
    }

    private async Task ProcessAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        // Hangfire can run the same job twice. The saved state decides, not the fact that the job was started.
        if (!await idempotencyStore.TryMarkProcessingAsync(paymentEvent, cancellationToken))
        {
            return;
        }

        bool delivered;

        try
        {
            var orchestrator = orchestrators.FirstOrDefault(x => x.CanHandle(paymentEvent.Purpose));
            delivered = orchestrator is not null && await orchestrator.HandleAsync(paymentEvent, cancellationToken);
        }
        catch
        {
            await idempotencyStore.MarkAsync(paymentEvent, PaymentProcessingStatus.Failed, cancellationToken);
            throw;
        }

        // Outside the try on purpose. If this save fails, the payment stays in Processing and nobody orders again.
        await idempotencyStore.MarkAsync(
            paymentEvent,
            delivered ? PaymentProcessingStatus.Completed : PaymentProcessingStatus.Failed,
            cancellationToken);

        if (!delivered)
        {
            // No automatic retry. If the provider did not answer, we can't know whether it took the order.
            logger.Error("Paid, but not delivered", new { paymentEvent.Gateway, paymentEvent.PaymentId, paymentEvent.Purpose });
        }
    }
}
