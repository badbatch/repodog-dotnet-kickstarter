using Kickstarter.Domain.Entities;

namespace Kickstarter.Infrastructure.Notifications;

public interface INotificationSender
{
    NotificationChannel Channel { get; }
    Task SendAsync(Notification notification, CancellationToken cancellationToken);
}
