using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Contracts.Messages;

public sealed record CustomerMessageResponse(
    Guid Id,
    Guid? CustomerId,
    CustomerMessageKind Kind,
    string Email,
    string Subject,
    string Body,
    DateTimeOffset ReceivedAtUtc,
    CustomerMessageMetadata? Metadata = null
);

public sealed record CustomerMessagePage(
    IReadOnlyList<CustomerMessageResponse> Items,
    int Page,
    int PageSize,
    int TotalCount
);
