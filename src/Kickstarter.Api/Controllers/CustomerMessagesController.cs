using Asp.Versioning;
using FluentValidation;
using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Application.Features.Messages;
using Kickstarter.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Kickstarter.Api.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/messages")]
[Authorize]
public sealed class CustomerMessagesController(IMediator mediator, IValidator<SubmitCustomerMessageRequest> validator)
    : ApiControllerBase
{
    [HttpPost("contact", Name = "submitContactMessage")]
    public Task<Results<Created<CustomerMessageReceipt>, ProblemHttpResult>> SubmitContactAsync(
        SubmitCustomerMessageRequest request,
        CancellationToken cancellationToken
    ) => SubmitAsync(CustomerMessageKind.Contact, request, cancellationToken);

    [HttpPost("bug-reports", Name = "submitBugReport")]
    public Task<Results<Created<CustomerMessageReceipt>, ProblemHttpResult>> SubmitBugReportAsync(
        SubmitCustomerMessageRequest request,
        CancellationToken cancellationToken
    ) => SubmitAsync(CustomerMessageKind.BugReport, request, cancellationToken);

    private async Task<Results<Created<CustomerMessageReceipt>, ProblemHttpResult>> SubmitAsync(
        CustomerMessageKind kind,
        SubmitCustomerMessageRequest request,
        CancellationToken cancellationToken
    )
    {
        if (CurrentUserId is not { } userId)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
        }

        if (await ValidateAsync(request, validator, cancellationToken) is { } validationProblem)
        {
            return validationProblem;
        }

        return ToCreatedResult(
            await mediator.Send(new SubmitCustomerMessageCommand(kind, userId, request), cancellationToken),
            string.Empty
        );
    }
}
