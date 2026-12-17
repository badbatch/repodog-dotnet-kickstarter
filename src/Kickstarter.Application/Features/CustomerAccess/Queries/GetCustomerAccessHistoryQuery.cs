using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Results;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Queries;

public sealed record GetCustomerAccessHistoryQuery(Guid CustomerId, AdminListRequest Request)
    : IRequest<ApplicationResult<AdminPage<CustomerAccessChangeResponse>>>;
