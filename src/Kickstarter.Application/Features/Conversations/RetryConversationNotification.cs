using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Notifications;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Conversations;

public sealed record RetryConversationNotification(Guid ConversationId, Guid DeliveryId, int Attempt, Guid AdminId)
    : IRequest<ApplicationResult<NotificationAttemptResponse>>;

public sealed class RetryConversationNotificationHandler(
    IConversationRepository repository,
    INotificationService notifications,
    TimeProvider clock
) : IRequestHandler<RetryConversationNotification, ApplicationResult<NotificationAttemptResponse>>
{
    public async Task<ApplicationResult<NotificationAttemptResponse>> Handle(
        RetryConversationNotification request,
        CancellationToken cancellationToken
    )
    {
        var latest = await repository.GetLatestNotificationAsync(
            request.ConversationId,
            request.DeliveryId,
            cancellationToken
        );

        if (latest is null)
        {
            return ApplicationResult<NotificationAttemptResponse>.NotFound();
        }

        if (
            latest.Attempt != request.Attempt
            || latest.Status is not (NotificationStatus.Failed or NotificationStatus.Uncertain)
        )
        {
            return ApplicationResult<NotificationAttemptResponse>.Conflict(
                "Refresh the notification history before retrying."
            );
        }

        var conversation = await repository.FindAsync(request.ConversationId, null, false, cancellationToken);

        if (conversation is null)
        {
            return ApplicationResult<NotificationAttemptResponse>.NotFound();
        }

        var recipient = await repository.GetRecipientAsync(conversation.CustomerId, cancellationToken);

        var next = new ConversationNotification
        {
            ConversationId = latest.ConversationId,
            DeliveryId = latest.DeliveryId,
            Attempt = latest.Attempt + 1,
            Channel = latest.Channel,
            Template = latest.Template,
            Recipient = recipient?.Email ?? string.Empty,
            RecipientFirstName = latest.RecipientFirstName,
            RequestedAtUtc = clock.GetUtcNow(),
            RequestedByAdminId = request.AdminId,
        };

        notifications.QueueNotification(next);

        return await repository.TrySaveRetryAsync(cancellationToken)
            ? ApplicationResult<NotificationAttemptResponse>.Success(next.ToResponse())
            : ApplicationResult<NotificationAttemptResponse>.Conflict("This attempt has already been retried.");
    }
}
