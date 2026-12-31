using Microsoft.Extensions.Options;
using Project.Application.Interfaces;
using Project.Application.Responses.Auth;
using Project.Domain.Entities;
using Project.Domain.Exceptions;
using Project.Domain.Options;
using Project.Domain.UnitsOfWork;

namespace Project.Infrastructure.Identity.Services;

/// <summary>
/// Checks the PIN of one phone. The order of the checks matters: a locked PIN is refused before the PIN itself is compared.
/// </summary>
public partial class PinCodeService(
    IIdentityUnitOfWork identityUnitOfWork,
    IOptions<PinCodeOptions> pinCodeOptions) : IPinCodeService
{
    private readonly PinCodeOptions _options = pinCodeOptions.Value;

    public async Task<PinValidationResult> ValidatePinAsync(string pin, string deviceId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        var pinRecord = await identityUnitOfWork.UserPinCodes.GetFirstOrDefaultAsync(
            where: x => x.DeviceId == deviceId && x.IsActive,
            orderBy: x => x.DeviceId,
            cancellationToken: cancellationToken);

        if (pinRecord is null)
        {
            return PinValidationResult.Failure(PinValidationError.NotFound);
        }

        // Even the right PIN is refused now. A different answer would tell the attacker that the guess was good.
        if (pinRecord.LockedUntilUtc > now)
        {
            return PinValidationResult.Locked(pinRecord.LockedUntilUtc.Value);
        }

        if (pinRecord.ExpiresOnUtc < now)
        {
            pinRecord.IsActive = false;
            await identityUnitOfWork.SaveChangesAsync(cancellationToken);
            return PinValidationResult.Failure(PinValidationError.Expired);
        }

        var result = VerifyPin(pin, pinRecord.PinHash)
            ? RecordSuccess(pinRecord, now)
            : RecordFailure(pinRecord, now);

        await identityUnitOfWork.SaveChangesAsync(cancellationToken);
        return result;
    }

    private static PinValidationResult RecordSuccess(UserPinCode pinRecord, DateTimeOffset now)
    {
        pinRecord.FailedAttempts = 0;
        pinRecord.LockoutCount = 0;
        pinRecord.LockedUntilUtc = null;
        pinRecord.LastUsedOnUtc = now;

        return PinValidationResult.Success(pinRecord.UserId);
    }

    private PinValidationResult RecordFailure(UserPinCode pinRecord, DateTimeOffset now)
    {
        // Not reset when a lock ends. After the first lock, every new mistake locks the PIN again, and for longer.
        pinRecord.FailedAttempts++;

        if (pinRecord.FailedAttempts < _options.MaxFailedAttempts)
        {
            return PinValidationResult.Incorrect(_options.MaxFailedAttempts - pinRecord.FailedAttempts);
        }

        pinRecord.LockoutCount++;
        pinRecord.LockedUntilUtc = now.AddMinutes(CalculateLockoutMinutes(pinRecord.LockoutCount));

        return PinValidationResult.Locked(pinRecord.LockedUntilUtc.Value);
    }

    // With the default settings: 5, 10, 20, 40 and then always 60 minutes.
    private double CalculateLockoutMinutes(int lockoutCount)
    {
        var minutes = _options.BaseLockoutMinutes * Math.Pow(_options.BackoffMultiplier, lockoutCount - 1);
        return Math.Min(minutes, _options.MaxLockoutMinutes);
    }
}
