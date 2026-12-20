using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using FluentValidation;
using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Features.Conversations;
using Kickstarter.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Kickstarter.Api.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/conversations")]
[Authorize]
public sealed class ConversationsController(
    IMediator mediator,
    IValidator<SendConversationMessageRequest> messageValidator,
    IValidator<StartConversationRequest> validator
) : ApiControllerBase
{
    [HttpGet(Name = "listMyConversations")]
    public async Task<Results<Ok<ConversationPage<ConversationSummary>>, ProblemHttpResult>> ListAsync(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default
    )
    {
        if (CurrentUserId is not Guid userId)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
        }

        return TypedResults.Ok(await mediator.Send(new ListMyConversations(userId, page, pageSize), cancellationToken));
    }

    [HttpGet("{id:guid}", Name = "getMyConversation")]
    public async Task<Results<Ok<ConversationResponse>, ProblemHttpResult>> GetAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
    ) =>
        CurrentUserId is Guid userId
            ? ToOkResult(await mediator.Send(new ReadConversation(id, userId), cancellationToken))
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);

    [HttpPost("{id:guid}/messages", Name = "sendMyConversationMessage")]
    public async Task<Results<Ok<ConversationReceipt>, ProblemHttpResult>> SendMessageAsync(
        [FromRoute] Guid id,
        SendConversationMessageRequest request,
        CancellationToken cancellationToken
    )
    {
        if (await ValidateAsync(request, messageValidator, cancellationToken) is { } validationProblem)
        {
            return validationProblem;
        }

        return CurrentUserId is Guid userId
            ? ToOkResult(
                await mediator.Send(new SendConversationMessage(id, userId, false, request), cancellationToken)
            )
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
    }

    [HttpPost("contact", Name = "startContactConversation")]
    public Task<Results<Created<StartConversationReceipt>, ProblemHttpResult>> StartContactConversationAsync(
        StartConversationRequest request,
        CancellationToken cancellationToken
    ) => StartAsync(ConversationKind.Contact, request, cancellationToken);

    [HttpPost("bug-reports", Name = "startBugReportConversation")]
    public Task<Results<Created<StartConversationReceipt>, ProblemHttpResult>> StartBugReportConversationAsync(
        StartConversationRequest request,
        CancellationToken cancellationToken
    ) => StartAsync(ConversationKind.BugReport, request, cancellationToken);

    private async Task<Results<Created<StartConversationReceipt>, ProblemHttpResult>> StartAsync(
        ConversationKind kind,
        StartConversationRequest request,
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
            await mediator.Send(new StartConversationCommand(kind, userId, request), cancellationToken),
            string.Empty
        );
    }
}
