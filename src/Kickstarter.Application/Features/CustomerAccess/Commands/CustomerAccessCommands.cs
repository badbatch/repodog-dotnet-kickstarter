using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Results;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Commands;

public sealed record BlockCustomerAccessCommand(Guid CustomerId, Guid AdminId, ChangeCustomerAccessRequest Request)
    : IRequest<ApplicationResult<CustomerAccessResponse>>;

public sealed record RestoreCustomerAccessCommand(Guid CustomerId, Guid AdminId, ChangeCustomerAccessRequest Request)
    : IRequest<ApplicationResult<CustomerAccessResponse>>;
