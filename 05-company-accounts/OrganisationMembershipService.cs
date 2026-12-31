using Microsoft.AspNetCore.Identity;
using Project.Domain.Entities;
using Project.Domain.UnitsOfWork;

namespace Project.Infrastructure.Services;

/// <summary>
/// Removes a person from a company. The person may still work for another one, so the account is not simply deleted.
/// </summary>
public class OrganisationMembershipService(
    UserManager<User> userManager,
    IIdentityUnitOfWork unitOfWork)
{
    public async Task RemoveUserAsync(Guid userId, Guid organisationId, CancellationToken cancellationToken)
    {
        // All steps or none. Stopping halfway could leave a person without a company but with an active account.
        await unitOfWork.BeginTransactionAsync(cancellationToken);

        try
        {
            await unitOfWork.UserOrganisations.DeleteUserOrganisationAsync(userId, organisationId, cancellationToken);

            var remaining = await unitOfWork.UserOrganisations.GetAsync(
                where: x => x.UserId == userId,
                cancellationToken: cancellationToken);

            if (remaining.Count > 0)
            {
                EnsureDefaultCompany(remaining);
            }
            else
            {
                await CloseAccountAsync(userId, cancellationToken);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }

    // The default company decides which rules apply at login, so there always has to be one.
    private static void EnsureDefaultCompany(List<UserOrganisation> memberships)
    {
        if (!memberships.Any(x => x.IsDefault))
        {
            memberships.MinBy(x => x.CreatedOnUtc)!.IsDefault = true;
        }
    }

    private async Task CloseAccountAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new KeyNotFoundException("User not found.");

        user.IsActive = false;
        user.IsDeleted = true;

        // UserManager returns errors instead of throwing them. Without this check the transaction would be saved anyway.
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("The account could not be closed.");
        }

        var refreshTokens = await unitOfWork.RefreshTokens.GetAsync(
            where: x => x.UserId == userId && x.RevokedAt == null,
            cancellationToken: cancellationToken);

        // Without this, the person could get new access tokens until the refresh token expires.
        foreach (var token in refreshTokens)
        {
            token.RevokedAt = DateTimeOffset.UtcNow;
            token.ReasonRevoked = "Account closed";
        }
    }
}
