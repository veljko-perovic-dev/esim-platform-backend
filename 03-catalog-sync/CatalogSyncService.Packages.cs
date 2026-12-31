using Project.Application.Responses.Packages;
using Project.Domain.Entities.Provider;

namespace Project.ProviderIntegration.Services;

/// <summary>
/// The part that works with packages. Countries and operators follow the same steps.
/// </summary>
public partial class CatalogSyncService
{
    private async Task HideRemovedPackagesAsync(List<CatalogCountry> catalog, CancellationToken cancellationToken)
    {
        var offeredIds = catalog
            .SelectMany(country => country.Operators)
            .SelectMany(op => op.Packages)
            .Select(package => package.Id)
            .ToHashSet();

        var ourPackages = await unitOfWork.ProviderPackages.GetAsync(cancellationToken);

        // Hidden and not deleted, because old orders still point to these packages.
        foreach (var package in ourPackages.Where(package => !offeredIds.Contains(package.ApiId)))
        {
            package.IsDeleted = true;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task SyncPackagesAsync(
        ProviderOperator operatorEntity,
        IReadOnlyCollection<CatalogPackage> packagesFromApi,
        Dictionary<string, ProviderPackage> existingPackages,
        CancellationToken cancellationToken)
    {
        foreach (var packageFromApi in packagesFromApi)
        {
            var package = existingPackages.GetValueOrDefault(packageFromApi.Id)
                ?? await FindHiddenPackageAsync(packageFromApi.Id, cancellationToken);

            if (package is null)
            {
                unitOfWork.ProviderPackages.Add(CreatePackage(operatorEntity.Id, packageFromApi));
                continue;
            }

            // The package is on sale again, or the provider moved it to another operator.
            package.IsDeleted = false;
            package.OperatorId = operatorEntity.Id;
            UpdatePackage(package, packageFromApi);
        }

        // EF Core compares every package with the values it loaded and writes only those that changed.
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// A normal query does not see hidden packages. Without this one, a package that comes back
    /// would look new, and the insert would fail because its id is already in the table.
    /// </summary>
    private Task<ProviderPackage?> FindHiddenPackageAsync(string apiId, CancellationToken cancellationToken)
    {
        return unitOfWork.ProviderPackages.GetFirstOrDefaultAsync<ProviderPackage>(
            where: package => package.ApiId == apiId,
            orderBy: package => package.Id,
            ignoreQueryFilters: true,
            cancellationToken: cancellationToken);
    }
}
