namespace Kickstarter.Application.Contracts.Messages;

public sealed record SubmitCustomerMessageRequest(
    string Email,
    string Subject,
    string Body,
    CustomerMessageMetadata? Metadata = null
);

public sealed record CustomerMessageMetadata(string? RequestId = null, string? CorrelationId = null);

public sealed record CustomerMessageReceipt(Guid Id);
