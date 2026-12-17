using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Features.CustomerAccess.Queries;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Handlers;

public sealed class AdminUserQueryHandler(ICustomerAccessRepository repository)
    : IRequestHandler<GetAdminUsersQuery, ApplicationResult<AdminPage<AdminUserResponse>>>,
        IRequestHandler<GetAdminUserQuery, ApplicationResult<AdminUserResponse>>
{
    public async Task<ApplicationResult<AdminPage<AdminUserResponse>>> Handle(
        GetAdminUsersQuery query,
        CancellationToken cancellationToken
    )
    {
        var page = await repository.GetUsersAsync(query.Request, query.AccessStatus, cancellationToken);

        return ApplicationResult<AdminPage<AdminUserResponse>>.Success(
            new(page.Items.Select(user => user.ToAdminResponse()).ToArray(), page.Page, page.PageSize, page.TotalCount)
        );
    }

    public async Task<ApplicationResult<AdminUserResponse>> Handle(
        GetAdminUserQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await repository.GetUserAsync(query.Id, cancellationToken);

        if (user is null)
        {
            return ApplicationResult<AdminUserResponse>.NotFound();
        }

        var latest = await repository.GetAccessChangeAsync(user.Id, user.AccessVersion, cancellationToken);
        return ApplicationResult<AdminUserResponse>.Success(user.ToAdminResponse(latest));
    }
}
