using Kickstarter.Domain.Enums;

namespace Kickstarter.Domain.Entities;

public sealed class CustomerMessage
{
    public Guid Id { get; set; }
    public Guid? CustomerId { get; set; }
    public CustomerMessageKind Kind { get; set; }
    public required string Email { get; set; }
    public required string Subject { get; set; }
    public required string Body { get; set; }
    public const int DiagnosticIdMaxLength = 256;

    public string? RequestId { get; set; }
    public string? CorrelationId { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
}
