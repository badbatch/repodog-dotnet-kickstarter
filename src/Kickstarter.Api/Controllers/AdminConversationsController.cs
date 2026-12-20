using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using FluentValidation;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Features.Conversations;
using Kickstarter.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Kickstarter.Api.Controllers;

[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin/conversations")]
[Authorize(Policy = AuthorizationPolicies.AdminAccess)]
public sealed class AdminConversationsController(
    IMediator mediator,
    IValidator<SendConversationMessageRequest> messageValidator
) : ApiControllerBase
{
    [HttpGet(Name = "getAdminConversations")]
    public async Task<Ok<ConversationPage<AdminConversationSummary>>> GetConversationsAsync(
        [FromQuery] ConversationStatus? status = null,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 25,
        CancellationToken cancellationToken = default
    )
    {
        return TypedResults.Ok(
            await mediator.Send(new GetAdminConversationsQuery(status, page, pageSize), cancellationToken)
        );
    }

    [HttpGet("{id:guid}", Name = "getAdminConversation")]
    public async Task<Results<Ok<ConversationResponse>, ProblemHttpResult>> GetAsync(
        [FromRoute] Guid id,
        CancellationToken cancellationToken
    ) => ToOkResult(await mediator.Send(new ReadConversation(id, null), cancellationToken));

    [HttpPost("{id:guid}/messages", Name = "sendAdminConversationMessage")]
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

        return CurrentUserId is Guid adminId
            ? ToOkResult(
                await mediator.Send(new SendConversationMessage(id, adminId, true, request), cancellationToken)
            )
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
    }

    [HttpPost("{id:guid}/notifications/{deliveryId:guid}/{attempt:int}/retry", Name = "retryConversationNotification")]
    public async Task<Results<Ok<NotificationAttemptResponse>, ProblemHttpResult>> RetryNotificationAsync(
        [FromRoute] Guid id,
        [FromRoute] Guid deliveryId,
        [FromRoute, Range(1, int.MaxValue)] int attempt,
        CancellationToken cancellationToken
    ) =>
        CurrentUserId is Guid adminId
            ? ToOkResult(
                await mediator.Send(
                    new RetryConversationNotification(id, deliveryId, attempt, adminId),
                    cancellationToken
                )
            )
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);

    [HttpPost("{id:guid}/resolve", Name = "resolveAdminConversation")]
    public async Task<Results<Ok<ConversationReceipt>, ProblemHttpResult>> ResolveAsync(
        [FromRoute] Guid id,
        ResolveRequest request,
        CancellationToken cancellationToken
    ) =>
        CurrentUserId is Guid adminId
            ? ToOkResult(await mediator.Send(new ResolveConversation(id, adminId, request.Version), cancellationToken))
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);
}
