using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Mapping;

public static class ConversationMappings
{
    extension(StartConversationRequest request)
    {
        public Conversation ToEntity(ConversationKind kind, Guid customerId, DateTimeOffset now)
        {
            var conversation = new Conversation
            {
                Kind = kind,
                RequestId = request.Metadata?.RequestId,
                CorrelationId = request.Metadata?.CorrelationId,
                CustomerId = customerId,
                Email = request.Email.Trim(),
                Subject = request.Subject.Trim(),
            };

            conversation.AddMessage(request.Body, null, now);
            return conversation;
        }
    }

    extension(Conversation conversation)
    {
        public ConversationResponse ToResponse(bool includeAdminIds)
        {
            var summary = new ConversationSummary(
                conversation.Id,
                conversation.Subject,
                conversation.Kind,
                conversation.Status,
                conversation.LastMessageAtUtc
            );

            var entries = conversation
                .Messages.OrderBy(message => message.Id)
                .Select(message => new ConversationEntry(
                    message.Body,
                    message.SentAtUtc,
                    message.IsSystem || message.AdminId.HasValue,
                    includeAdminIds ? message.AdminId : null,
                    message.IsSystem
                ))
                .ToList();

            var notifications = includeAdminIds
                ? conversation
                    .Notifications.OrderByDescending(item => item.RequestedAtUtc)
                    .ThenByDescending(item => item.Attempt)
                    .Select(item => item.ToResponse())
                    .ToArray()
                : null;

            return new(summary, conversation.Version, entries, notifications);
        }
    }

    extension(Notification item)
    {
        public NotificationAttemptResponse ToResponse() =>
            new(
                item.DeliveryId,
                item.Attempt,
                item.Status.ToString().ToLowerInvariant(),
                item.RequestedAtUtc,
                item.CompletedAtUtc,
                item.RequestedByAdminId
            );
    }
}
