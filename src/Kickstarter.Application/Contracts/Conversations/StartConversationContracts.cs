namespace Kickstarter.Application.Contracts.Conversations;

public sealed record StartConversationRequest(
    string Email,
    string Subject,
    string Body,
    ConversationMetadata? Metadata = null
);

public sealed record ConversationMetadata(string? RequestId = null, string? CorrelationId = null);

public sealed record StartConversationReceipt(Guid Id);
