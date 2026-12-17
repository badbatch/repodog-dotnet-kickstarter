using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Notifications;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Conversations;

public sealed record ReadConversation(Guid Id, Guid? OwnerId) : IRequest<ApplicationResult<ConversationResponse>>;

public sealed record SendConversationMessage(
    Guid Id,
    Guid ActorId,
    bool IsAdmin,
    SendConversationMessageRequest Request
) : IRequest<ApplicationResult<ConversationReceipt>>;

public sealed record ResolveConversation(Guid Id, Guid AdminId, Guid Version)
    : IRequest<ApplicationResult<ConversationReceipt>>;

public sealed class ConversationHandler(
    IConversationRepository repository,
    TimeProvider clock,
    INotificationService notifications,
    ConversationFactory factory
)
    : IRequestHandler<ReadConversation, ApplicationResult<ConversationResponse>>,
        IRequestHandler<SendConversationMessage, ApplicationResult<ConversationReceipt>>,
        IRequestHandler<ResolveConversation, ApplicationResult<ConversationReceipt>>
{
    public async Task<ApplicationResult<ConversationResponse>> Handle(
        ReadConversation request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(request.Id, request.OwnerId, true, cancellationToken);

        return conversation is null
            ? ApplicationResult<ConversationResponse>.NotFound()
            : ApplicationResult<ConversationResponse>.Success(conversation.ToResponse(request.OwnerId is null));
    }

    public async Task<ApplicationResult<ConversationReceipt>> Handle(
        SendConversationMessage request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(
            request.Id,
            request.IsAdmin ? null : request.ActorId,
            false,
            cancellationToken
        );

        if (conversation is null)
        {
            return ApplicationResult<ConversationReceipt>.NotFound();
        }

        if (conversation.Version != request.Request.Version)
        {
            return StaleConversation();
        }

        conversation.AddMessage(request.Request.Body, request.IsAdmin ? request.ActorId : null, clock.GetUtcNow());
        bool? queued = null;

        if (request.IsAdmin)
        {
            var recipient = await repository.GetRecipientAsync(conversation.CustomerId, cancellationToken);
            var notification = factory.CreateNotification(conversation, recipient, request.ActorId);
            notifications.QueueNotification(notification);
            queued = notification.Status == NotificationStatus.Pending;
        }

        await repository.SaveAsync(cancellationToken);
        return ApplicationResult<ConversationReceipt>.Success(new(conversation.Id, conversation.Version, queued));
    }

    public async Task<ApplicationResult<ConversationReceipt>> Handle(
        ResolveConversation request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(request.Id, null, false, cancellationToken);

        if (conversation is null)
        {
            return ApplicationResult<ConversationReceipt>.NotFound();
        }

        if (conversation.Version != request.Version || conversation.Status == ConversationStatus.Resolved)
        {
            return StaleConversation();
        }

        conversation.Resolve(request.AdminId, clock.GetUtcNow());
        await repository.SaveAsync(cancellationToken);
        return ApplicationResult<ConversationReceipt>.Success(new(conversation.Id, conversation.Version, null));
    }

    private static ApplicationResult<ConversationReceipt> StaleConversation() =>
        ApplicationResult<ConversationReceipt>.Conflict("Refresh the conversation before continuing.");
}
