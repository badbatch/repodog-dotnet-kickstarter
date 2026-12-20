using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using FluentValidation;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Features.CustomerAccess.Commands;
using Kickstarter.Application.Features.CustomerAccess.Queries;
using Kickstarter.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Kickstarter.Api.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/users")]
[Authorize(Policy = AuthorizationPolicies.AdminAccess)]
public sealed class AdminCustomerAccessController(
    IMediator mediator,
    IValidator<ChangeCustomerAccessRequest> accessValidator
) : ApiControllerBase
{
    [HttpGet(Name = "getAdminUsers")]
    public async Task<Results<Ok<AdminPage<AdminUserResponse>>, ProblemHttpResult>> GetUsersAsync(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        [FromQuery, StringLength(256)] string? search = null,
        [FromQuery] CustomerAccessStatus? accessStatus = null,
        CancellationToken cancellationToken = default
    ) =>
        ToOkResult(
            await mediator.Send(
                new GetAdminUsersQuery(new AdminListRequest(page, pageSize, search), accessStatus),
                cancellationToken
            )
        );

    [HttpGet("{id:guid}", Name = "getAdminUserById")]
    public async Task<Results<Ok<AdminUserResponse>, ProblemHttpResult>> GetUserAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
    ) => ToOkResult(await mediator.Send(new GetAdminUserQuery(id), cancellationToken));

    [HttpPost("{id:guid}/block", Name = "blockCustomerAccess")]
    public async Task<Results<Ok<CustomerAccessResponse>, ProblemHttpResult>> BlockAsync(
        [FromRoute] Guid id,
        [FromBody] ChangeCustomerAccessRequest request,
        CancellationToken cancellationToken
    )
    {
        if (await ValidateAsync(request, accessValidator, cancellationToken) is { } validationProblem)
        {
            return validationProblem;
        }

        return CurrentUserId is Guid adminId
            ? ToOkResult(await mediator.Send(new BlockCustomerAccessCommand(id, adminId, request), cancellationToken))
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
    }

    [HttpPost("{id:guid}/restore", Name = "restoreCustomerAccess")]
    public async Task<Results<Ok<CustomerAccessResponse>, ProblemHttpResult>> RestoreAsync(
        [FromRoute] Guid id,
        [FromBody] ChangeCustomerAccessRequest request,
        CancellationToken cancellationToken
    )
    {
        if (await ValidateAsync(request, accessValidator, cancellationToken) is { } validationProblem)
        {
            return validationProblem;
        }

        return CurrentUserId is Guid adminId
            ? ToOkResult(await mediator.Send(new RestoreCustomerAccessCommand(id, adminId, request), cancellationToken))
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
    }

    [HttpGet("{id:guid}/access-history", Name = "getCustomerAccessHistory")]
    public async Task<Results<Ok<AdminPage<CustomerAccessChangeResponse>>, ProblemHttpResult>> GetHistoryAsync(
        [FromRoute] Guid id,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default
    ) =>
        ToOkResult(
            await mediator.Send(
                new GetCustomerAccessHistoryQuery(id, new AdminListRequest(page, pageSize)),
                cancellationToken
            )
        );
}
