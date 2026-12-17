using Kickstarter.Domain.Enums;

namespace Kickstarter.Domain.Entities;

public sealed class Conversation
{
    private readonly List<ConversationMessage> _messages = [];

    public ICollection<ConversationNotification> Notifications { get; } = [];
    public Guid Id { get; set; }
    public required Guid CustomerId { get; init; }
    public required ConversationKind Kind { get; init; }
    public required string Email { get; init; }
    public required string Subject { get; init; }
    public const int DiagnosticIdMaxLength = 256;
    public string? RequestId { get; init; }
    public string? CorrelationId { get; init; }
    public ConversationStatus Status { get; private set; }
    public DateTimeOffset LastMessageAtUtc { get; private set; }
    public Guid? ResolvedByAdminId { get; private set; }
    public DateTimeOffset? ResolvedAtUtc { get; private set; }
    public Guid Version { get; private set; }
    public IReadOnlyList<ConversationMessage> Messages => _messages;

    public void AddMessage(string body, Guid? adminId, DateTimeOffset sentAtUtc, bool isSystem = false)
    {
        _messages.Add(
            new ConversationMessage
            {
                Body = body.Trim(),
                AdminId = adminId,
                IsSystem = isSystem,
                SentAtUtc = sentAtUtc,
            }
        );

        LastMessageAtUtc = sentAtUtc;
        Status = isSystem || adminId.HasValue ? ConversationStatus.AwaitingCustomer : ConversationStatus.Open;
        ResolvedAtUtc = null;
        ResolvedByAdminId = null;
        Version = Guid.NewGuid();
    }

    public void Resolve(Guid adminId, DateTimeOffset resolvedAtUtc)
    {
        Status = ConversationStatus.Resolved;
        ResolvedAtUtc = resolvedAtUtc;
        ResolvedByAdminId = adminId;
        Version = Guid.NewGuid();
    }
}
