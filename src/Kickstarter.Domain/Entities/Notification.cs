namespace Kickstarter.Domain.Entities;

public enum NotificationTemplate
{
    NewSupportMessage,
}

public enum NotificationChannel
{
    Email,
}

public enum NotificationStatus
{
    Pending,
    Sending,
    Sent,
    Failed,
    Uncertain,
    Simulated,
}

public abstract class Notification
{
    public Guid Id { get; init; }
    public required Guid DeliveryId { get; init; }
    public int Attempt { get; init; } = 1;
    public Guid? RequestedByAdminId { get; init; }
    public required NotificationTemplate Template { get; init; }
    public string? RecipientFirstName { get; init; }
    public required NotificationChannel Channel { get; init; }
    public required string Recipient { get; init; }
    public DateTimeOffset RequestedAtUtc { get; init; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public NotificationStatus Status { get; set; }
}
