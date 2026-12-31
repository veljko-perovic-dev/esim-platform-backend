using Microsoft.Extensions.Caching.Memory;
using Project.Application.Interfaces;
using Project.Domain.Entities;
using Project.Domain.UnitsOfWork;

namespace Project.Infrastructure.Services;

/// <summary>
/// Finds the rules that a company set for its people: number of devices, length of the PIN, biometric login.
/// </summary>
public class OrganizationPolicyProvider(
    IIdentityUnitOfWork unitOfWork,
    IMemoryCache memoryCache) : IOrganizationPolicyProvider
{
    // Read at every login and almost never changed.
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromMinutes(30);

    public async Task<OrganisationDevicePolicy?> GetUserPolicyAsync(Guid userId, CancellationToken cancellationToken)
    {
        // A person can belong to several companies. The rules of the default one apply.
        var organisationId = await unitOfWork.UserOrganisations.GetFirstOrDefaultAsync(
            where: x => x.UserId == userId && x.IsDefault,
            orderBy: x => x.Id,
            projection: x => (Guid?)x.OrganisationId,
            cancellationToken: cancellationToken);

        return organisationId is null
            ? null
            : await GetPolicyAsync(organisationId.Value, cancellationToken);
    }

    public async Task<OrganisationDevicePolicy?> GetPolicyAsync(Guid organisationId, CancellationToken cancellationToken)
    {
        if (memoryCache.TryGetValue(CacheKey(organisationId), out OrganisationDevicePolicy? cached))
        {
            return cached;
        }

        var policy = await unitOfWork.OrganisationDevicePolicies.GetFirstOrDefaultAsync(
            where: x => x.OrganisationId == organisationId,
            orderBy: x => x.OrganisationId,
            cancellationToken: cancellationToken);

        if (policy is not null)
        {
            memoryCache.Set(CacheKey(organisationId), policy, CacheExpiration);
        }

        return policy;
    }

    /// <summary>
    /// Called when an admin changes the rules. A stricter rule must not wait half an hour.
    /// </summary>
    public void Forget(Guid organisationId)
    {
        memoryCache.Remove(CacheKey(organisationId));
    }

    private static string CacheKey(Guid organisationId) => $"org_policy_{organisationId}";
}
