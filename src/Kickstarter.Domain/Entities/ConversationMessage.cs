namespace Kickstarter.Domain.Entities;

public sealed class ConversationMessage
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }

    // A null admin ID identifies the customer who owns the conversation.
    public Guid? AdminId { get; set; }
    public required string Body { get; set; }
    public DateTimeOffset SentAtUtc { get; set; }
}
