using Kickstarter.Domain.Enums;

namespace Kickstarter.Domain.Entities;

public sealed class EntityChangeHistory
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ChangeSetId { get; init; }
    public required string EntityType { get; init; }
    public required string EntityKey { get; init; }
    public required EntityChangeOperation Operation { get; init; }
    public required string FieldName { get; init; }
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public Guid? ActorId { get; init; }
    public required DateTimeOffset OccurredAtUtc { get; init; }
}
