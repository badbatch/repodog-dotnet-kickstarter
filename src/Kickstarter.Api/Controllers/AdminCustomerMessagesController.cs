using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Application.Features.Messages;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Kickstarter.Api.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/messages")]
[Authorize(Roles = AuthorizationPolicies.CustomerMessageAdminRole)]
public sealed class AdminCustomerMessagesController(IMediator mediator) : ApiControllerBase
{
    [HttpGet(Name = "getAdminCustomerMessages")]
    public async Task<Ok<CustomerMessagePage>> GetAsync(
        [Range(1, int.MaxValue)] int page = 1,
        [Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default
    )
    {
        return TypedResults.Ok(await mediator.Send(new GetCustomerMessagesQuery(page, pageSize), cancellationToken));
    }
}
