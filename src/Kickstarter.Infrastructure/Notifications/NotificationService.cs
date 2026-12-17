using Kickstarter.Application.Notifications;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Kickstarter.Infrastructure.Data;

namespace Kickstarter.Infrastructure.Notifications;

public sealed class NotificationService(ApplicationDbContext db) : INotificationService
{
    public void QueueNotification(Notification notification)
    {
        notification.Status = NotificationStatus.Pending;
        db.Add(notification);
    }
}
