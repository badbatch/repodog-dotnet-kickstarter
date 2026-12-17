using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Notifications;

public interface INotificationService
{
    void QueueNotification(Notification notification);
}
