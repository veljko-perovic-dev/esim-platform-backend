using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using OtpNet;
using Project.Domain.Services;

namespace Project.Infrastructure.Identity.TokenProviders;

/// <summary>
/// Checks the six-digit code from an authenticator app. It accepts codes for a shorter time
/// than the provider built into ASP.NET Core Identity, and each code only once.
/// </summary>
public class CustomAuthenticatorTokenProvider<TUser>(ILoggingService logger) : IUserTwoFactorTokenProvider<TUser>
    where TUser : class
{
    private const int StepSeconds = 30;

    // Static, because Identity makes a new provider for every request. A normal field would forget the code right away.
    private static readonly ConcurrentDictionary<string, long> UsedCodes = new();

    public async Task<bool> ValidateAsync(string purpose, string token, UserManager<TUser> manager, TUser user)
    {
        var key = await manager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        // The clock on a phone can be slightly off, so the codes before and after the current one are fine too.
        var totp = new Totp(Base32Encoding.ToBytes(key), step: StepSeconds, totpSize: 6);
        if (!totp.VerifyTotp(token, out var step, new VerificationWindow(previous: 1, future: 1)))
        {
            return false;
        }

        ForgetOldCodes();

        // TryAdd lets in only one of two requests that arrive with the same code at the same moment.
        var userId = await manager.GetUserIdAsync(user);
        if (!UsedCodes.TryAdd($"{userId}:{step}", step))
        {
            logger.Warning("Two-factor code used twice", new { UserId = userId });
            return false;
        }

        return true;
    }

    public async Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<TUser> manager, TUser user)
    {
        return !string.IsNullOrWhiteSpace(await manager.GetAuthenticatorKeyAsync(user));
    }

    public Task<string> GenerateAsync(string purpose, UserManager<TUser> manager, TUser user)
    {
        throw new NotSupportedException("The code is made by the authenticator app.");
    }

    private static void ForgetOldCodes()
    {
        var currentStep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / StepSeconds;

        foreach (var code in UsedCodes.Where(code => currentStep - code.Value > 2))
        {
            UsedCodes.TryRemove(code);
        }
    }
}
