using Kickstarter.Domain.Enums;

namespace Kickstarter.Domain.Entities;

public sealed class CustomerAccessChange
{
    public long Sequence { get; private init; }
    public required Guid Id { get; init; }
    public required Guid CustomerId { get; init; }
    public required CustomerAccessStatus PreviousStatus { get; init; }
    public required CustomerAccessStatus Status { get; init; }
    public required string Reason { get; init; }
    public required Guid ChangedByAdminId { get; init; }
    public required DateTimeOffset ChangedAtUtc { get; init; }
}
