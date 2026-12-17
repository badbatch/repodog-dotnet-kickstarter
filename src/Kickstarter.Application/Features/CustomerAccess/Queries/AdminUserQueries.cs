using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Results;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Queries;

public sealed record GetAdminUsersQuery(AdminListRequest Request, CustomerAccessStatus? AccessStatus)
    : IRequest<ApplicationResult<AdminPage<AdminUserResponse>>>;

public sealed record GetAdminUserQuery(Guid Id) : IRequest<ApplicationResult<AdminUserResponse>>;
