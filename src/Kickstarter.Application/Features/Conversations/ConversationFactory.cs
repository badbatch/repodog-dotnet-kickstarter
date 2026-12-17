using Kickstarter.Application.Repositories;
using Kickstarter.Application.Templates;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Features.Conversations;

public sealed class ConversationFactory(ITemplateRenderer renderer, TimeProvider clock)
{
    public Conversation CreateSupportConversation(ApplicationUser customer)
    {
        var content = renderer.RenderSupportConversation(new SupportConversationModel(customer.FirstName?.Trim()));

        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            Kind = ConversationKind.Support,
            Email = customer.Email ?? string.Empty,
            Subject = content.Subject,
        };

        conversation.AddMessage(content.Body, null, clock.GetUtcNow(), isSystem: true);
        return conversation;
    }

    public ConversationNotification CreateNotification(
        Conversation conversation,
        ConversationRecipient? recipient,
        Guid? adminId
    ) =>
        new()
        {
            ConversationId = conversation.Id,
            // Each reply changes the version. Retries keep the original delivery ID.
            DeliveryId = conversation.Version,
            Channel = NotificationChannel.Email,
            Template = NotificationTemplate.NewSupportMessage,
            Recipient = recipient?.Email ?? string.Empty,
            RecipientFirstName = recipient?.FirstName?.Trim(),
            RequestedAtUtc = clock.GetUtcNow(),
            RequestedByAdminId = adminId,
        };
}
