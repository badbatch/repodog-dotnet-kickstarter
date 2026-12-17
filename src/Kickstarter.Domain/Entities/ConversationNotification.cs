namespace Kickstarter.Domain.Entities;

public sealed class ConversationNotification : Notification
{
    public required Guid ConversationId { get; init; }
}
