using Microsoft.EntityFrameworkCore;
using Project.Application.Interfaces;
using Project.Application.Requests.Organisations;
using Project.Application.Responses.Organisations;
using Project.Domain.Pagination;
using Project.Infrastructure.Contexts;

namespace Project.Infrastructure.Queries;

/// <summary>
/// Orders of one company. The people are in one database and their orders in another, so this can't be a single query.
/// </summary>
public class OrganisationOrderQueries(
    IdentityAppDbContext identityDb,
    TelecomAppDbContext telecomDb) : IOrganisationOrderQueries
{
    public async Task<PagedList<OrganisationOrderDto>> GetPagedOrganisationOrdersAsync(
        GetOrganisationOrdersRequest request,
        CancellationToken cancellationToken)
    {
        // ToListAsync is needed: EF Core can't put tables from two databases into one query.
        var userIds = await identityDb.UserOrganisations
            .Where(x => x.OrganisationId == request.OrganisationId)
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);

        // The filter hides packages that are no longer sold, and an old order would lose the name of its package.
        // It is turned off for the whole query, so deleted orders have to be left out by hand.
        var orders = telecomDb.ProviderOrders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(x => userIds.Contains(x.UserId) && !x.IsDeleted);

        if (request.UserId is not null)
        {
            orders = orders.Where(x => x.UserId == request.UserId);
        }

        var totalCount = await orders.CountAsync(cancellationToken);

        // Sorting, paging and reading only these columns all happen in the database.
        var items = await orders
            .OrderByDescending(x => x.CreatedOnUtc)
            .ThenBy(x => x.Id)
            .Skip((request.CurrentPage - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new OrganisationOrderDto
            {
                Id = x.Id,
                UserId = x.UserId,
                Price = x.Price,
                Currency = x.Currency,
                CreatedOnUtc = x.CreatedOnUtc,
                PackageTitle = x.Package!.Title,
                PackageCountry = x.Package.Operator.Country.Title
            })
            .ToListAsync(cancellationToken);

        return new PagedList<OrganisationOrderDto>(items, request.CurrentPage, request.PageSize, totalCount);
    }
}
