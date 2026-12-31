using Project.Application.Interfaces;
using Project.Application.Responses.Packages;
using Project.Domain.Services;
using Project.Domain.UnitsOfWork;

namespace Project.ProviderIntegration.Services;

/// <summary>
/// Copies the provider's catalog into our database: countries, operators and packages.
/// </summary>
public partial class CatalogSyncService(
    IProviderHttpClient providerHttpClient,
    ITelecomUnitOfWork unitOfWork,
    ILoggingService logger)
{
    public async Task<bool> SyncAllPackagesAsync(CancellationToken cancellationToken)
    {
        // Everything is downloaded before the transaction starts, so a slow provider does not keep our tables locked.
        var catalog = await DownloadCatalogAsync(cancellationToken);

        // Whatever is missing from the download gets hidden. With half a catalog, or an empty one, that would be too much.
        if (catalog is null || catalog.Count == 0)
        {
            logger.Warning("Catalog could not be downloaded, keeping the current one");
            return false;
        }

        await unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            await SyncCountriesAsync(catalog, cancellationToken);
            await HideRemovedPackagesAsync(catalog, cancellationToken);
            await SyncOperatorsAndPackagesAsync(catalog, cancellationToken);

            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return true;
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<List<CatalogCountry>?> DownloadCatalogAsync(CancellationToken cancellationToken)
    {
        var countries = new List<CatalogCountry>();
        var page = 1;
        int lastPage;

        do
        {
            var response = await providerHttpClient.GetPackagesAsync(page, limit: 100, cancellationToken);

            if (response?.Data is null)
            {
                return null;
            }

            countries.AddRange(response.Data);
            lastPage = response.Meta.LastPage;
            page++;
        }
        while (page <= lastPage);

        return countries;
    }
}
