using Project.Application.Interfaces;
using Project.Application.Responses.Sims;
using Project.Domain.Services;

namespace Project.ProviderIntegration.Services;

/// <summary>
/// Reads how much data is left on several eSIMs. Each eSIM is a separate call, so they run in parallel.
/// </summary>
public class ProviderUsageService(
    IProviderHttpClient providerHttpClient,
    ILoggingService logger)
{
    // Fewer than the ten calls that the bulkhead allows, so a long list can't take all of them.
    private const int MaxConcurrency = 8;

    public async Task<List<SimUsageResponse>> GetUsagesAsync(
        IEnumerable<string> iccids,
        CancellationToken cancellationToken)
    {
        using var slots = new SemaphoreSlim(MaxConcurrency);

        var usages = await Task.WhenAll(
            iccids.Distinct().Select(iccid => GetUsageAsync(iccid, slots, cancellationToken)));

        return [.. usages.OfType<SimUsageResponse>()];
    }

    private async Task<SimUsageResponse?> GetUsageAsync(
        string iccid,
        SemaphoreSlim slots,
        CancellationToken cancellationToken)
    {
        await slots.WaitAsync(cancellationToken);

        try
        {
            return await providerHttpClient.GetUsageAsync(iccid, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One eSIM without data is better than an empty screen.
            logger.Error("Usage could not be read", new { Iccid = iccid }, ex);
            return null;
        }
        finally
        {
            slots.Release();
        }
    }
}
