using System.ComponentModel.DataAnnotations;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Contracts.Conversations;

public sealed record SendConversationMessageRequest([Required, StringLength(4000)] string Body, Guid Version);

public sealed record ResolveRequest(Guid Version);

public sealed record ConversationReceipt(Guid Id, Guid Version, bool? NotificationQueued);

public sealed record ConversationSummary(
    Guid Id,
    string Subject,
    ConversationKind Kind,
    ConversationStatus Status,
    DateTimeOffset LastMessageAtUtc
);

public sealed record ConversationEntry(
    string Body,
    DateTimeOffset SentAtUtc,
    bool FromSupport,
    Guid? AdminId,
    bool IsSystem
);

public sealed record NotificationAttemptResponse(
    Guid DeliveryId,
    int Attempt,
    string Status,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    Guid? RequestedByAdminId
);

public sealed record ConversationResponse(
    ConversationSummary Conversation,
    Guid Version,
    IReadOnlyList<ConversationEntry> Messages,
    IReadOnlyList<NotificationAttemptResponse>? Notifications
);

public sealed record ConversationPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
