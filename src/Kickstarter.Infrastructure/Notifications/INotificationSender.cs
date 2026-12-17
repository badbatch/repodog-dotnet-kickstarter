using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Infrastructure.Notifications;

public interface INotificationSender
{
    NotificationChannel Channel { get; }
    Task SendAsync(Notification notification, CancellationToken cancellationToken);
}
