using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Features.CustomerAccess.Queries;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Handlers;

public sealed class GetCustomerAccessHistoryHandler(ICustomerAccessRepository repository)
    : IRequestHandler<GetCustomerAccessHistoryQuery, ApplicationResult<AdminPage<CustomerAccessChangeResponse>>>
{
    public async Task<ApplicationResult<AdminPage<CustomerAccessChangeResponse>>> Handle(
        GetCustomerAccessHistoryQuery query,
        CancellationToken cancellationToken
    )
    {
        if (!await repository.UserExistsAsync(query.CustomerId, cancellationToken))
        {
            return ApplicationResult<AdminPage<CustomerAccessChangeResponse>>.NotFound();
        }

        var page = await repository.GetAccessHistoryAsync(query.CustomerId, query.Request, cancellationToken);

        return ApplicationResult<AdminPage<CustomerAccessChangeResponse>>.Success(
            new(page.Items.Select(change => change.ToResponse()).ToArray(), page.Page, page.PageSize, page.TotalCount)
        );
    }
}
