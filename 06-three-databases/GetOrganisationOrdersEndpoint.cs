using FastEndpoints;
using Project.Application.Interfaces;
using Project.Application.Requests.Organisations;
using Project.Application.Responses.Organisations;
using Project.Domain.Constants;
using Project.Domain.Identity.Context;
using Project.Domain.Pagination;

namespace Project.WebAPI.Features.Organisations;

/// <summary>
/// One endpoint is one class: its address, who may call it and what it does.
/// </summary>
public class GetOrganisationOrdersEndpoint(
    IOrganisationOrderQueries orderQueries,
    IUserContext userContext) : Endpoint<GetOrganisationOrdersRequest, PagedList<OrganisationOrderDto>>
{
    public override void Configure()
    {
        Get("organisations/{organisation_id:guid}/orders");
        Policies(Constants.Policy.OrganisationManager);
    }

    public override async Task HandleAsync(GetOrganisationOrdersRequest request, CancellationToken cancellationToken)
    {
        // The policy says that the caller is a manager, but not of which company.
        // The id in the address can be changed by hand, and the one in the token can't.
        if (request.OrganisationId != userContext.OrganisationId && !User.IsInRole(Constants.Roles.SuperAdmin))
        {
            await Send.ForbiddenAsync(cancellationToken);
            return;
        }

        var orders = await orderQueries.GetPagedOrganisationOrdersAsync(request, cancellationToken);
        await Send.OkAsync(orders, cancellationToken);
    }
}
