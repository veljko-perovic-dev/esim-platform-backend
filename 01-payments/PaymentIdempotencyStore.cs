using Microsoft.EntityFrameworkCore;
using Npgsql;
using Project.Application.Interfaces;
using Project.Domain.Entities.Payment;
using Project.Domain.Events.Payments;
using Project.Domain.UnitsOfWork;
using Project.Infrastructure.UnitsOfWork.Generic;

namespace Project.Infrastructure.Services;

/// <summary>
/// Remembers what happened to each payment: Pending, Processing, Completed or Failed.
/// </summary>
public class PaymentIdempotencyStore(ITelecomUnitOfWork unitOfWork) : IPaymentIdempotencyStore
{
    public async Task<bool> TryInsertPendingAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        if (await FindAsync(paymentEvent, cancellationToken) is not null)
        {
            return false;
        }

        unitOfWork.PaymentProcessings.Add(new PaymentProcessing
        {
            Gateway = paymentEvent.Gateway,
            PaymentId = paymentEvent.PaymentId,
            EventType = paymentEvent.EventType,
            Status = PaymentProcessingStatus.Pending
        });

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return true;
        }
        // Two equal messages can pass the check above at the same moment. The unique index lets only one of them in.
        // Any other database error goes on: the gateway gets an error and will send the message again.
        catch (DataAccessException ex) when (IsUniqueViolation(ex))
        {
            return false;
        }
    }

    public async Task<bool> TryMarkProcessingAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        var payment = await FindAsync(paymentEvent, cancellationToken);

        // Failed may start again. Processing may not: we don't know how far the previous attempt got.
        if (payment is not { Status: PaymentProcessingStatus.Pending or PaymentProcessingStatus.Failed })
        {
            return false;
        }

        payment.Status = PaymentProcessingStatus.Processing;
        payment.AttemptCount++;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task MarkAsync(PaymentSucceededEvent paymentEvent, string status, CancellationToken cancellationToken)
    {
        var payment = await FindAsync(paymentEvent, cancellationToken)
            ?? throw new KeyNotFoundException($"Payment {paymentEvent.PaymentId} was never saved.");

        payment.Status = status;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private Task<PaymentProcessing?> FindAsync(PaymentSucceededEvent paymentEvent, CancellationToken cancellationToken)
    {
        return unitOfWork.PaymentProcessings.GetFirstOrDefaultAsync(
            where: x => x.Gateway == paymentEvent.Gateway
                     && x.PaymentId == paymentEvent.PaymentId
                     && x.EventType == paymentEvent.EventType,
            orderBy: x => x.Id,
            cancellationToken: cancellationToken);
    }

    // The Unit of Work wraps the error from EF Core, and EF Core wraps the one from PostgreSQL.
    private static bool IsUniqueViolation(DataAccessException ex)
    {
        return ex.InnerException is DbUpdateException
        {
            InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
        };
    }
}
