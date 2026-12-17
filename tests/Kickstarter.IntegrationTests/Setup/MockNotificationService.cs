using Kickstarter.Application.Notifications;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Kickstarter.Infrastructure.Data;

namespace Kickstarter.IntegrationTests.Setup;

internal sealed class MockNotificationService(ApplicationDbContext db) : INotificationService
{
    public void QueueNotification(Notification notification)
    {
        notification.Status = NotificationStatus.Simulated;
        db.Add(notification);
    }
}
