using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Contracts.Conversations;

public sealed record AdminConversationSummary(
    Guid Id,
    Guid CustomerId,
    ConversationKind Kind,
    string Email,
    string Subject,
    string Body,
    DateTimeOffset ReceivedAtUtc,
    ConversationStatus Status,
    DateTimeOffset LastMessageAtUtc,
    Guid? ResolvedByAdminId,
    DateTimeOffset? ResolvedAtUtc,
    Guid Version,
    ConversationMetadata? Metadata
);
