using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Kickstarter.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kickstarter.Infrastructure.Notifications;

public sealed class NotificationProcessor(
    ApplicationDbContext db,
    IEnumerable<INotificationSender> senders,
    TimeProvider clock,
    ILogger<NotificationProcessor> logger
)
{
    private readonly Dictionary<NotificationChannel, INotificationSender> _senders = senders.ToDictionary(sender =>
        sender.Channel
    );

    public async Task ProcessBatchAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();

        // The provider may have accepted a message before a process stopped. Never replay it automatically.
        await db
            .Notifications.Where(item =>
                item.Status == NotificationStatus.Sending && item.StartedAtUtc < now.AddMinutes(-5)
            )
            .ExecuteUpdateAsync(
                update =>
                    update
                        .SetProperty(item => item.Status, NotificationStatus.Uncertain)
                        .SetProperty(item => item.CompletedAtUtc, now),
                token
            );

        var pending = await db
            .Notifications.AsNoTracking()
            .Where(item => item.Status == NotificationStatus.Pending)
            .OrderBy(item => item.RequestedAtUtc)
            .ThenBy(item => item.Id)
            .Take(25)
            .ToArrayAsync(token);

        foreach (var item in pending)
        {
            var attempt = db.Notifications.Where(row => row.Id == item.Id);
            var started = clock.GetUtcNow();

            // Only one API instance can claim a given attempt.
            var claimed = await attempt
                .Where(row => row.Status == NotificationStatus.Pending)
                .ExecuteUpdateAsync(
                    update =>
                        update
                            .SetProperty(row => row.Status, NotificationStatus.Sending)
                            .SetProperty(row => row.StartedAtUtc, started),
                    token
                );

            if (claimed == 0)
            {
                continue;
            }

            var status = await SendAsync(item, token);
            var completed = clock.GetUtcNow();

            await attempt
                .Where(row => row.Status == NotificationStatus.Sending)
                .ExecuteUpdateAsync(
                    update =>
                        update.SetProperty(row => row.Status, status).SetProperty(row => row.CompletedAtUtc, completed),
                    token
                );
        }
    }

    private async Task<NotificationStatus> SendAsync(Notification item, CancellationToken token)
    {
        if (!_senders.TryGetValue(item.Channel, out var sender))
        {
            return NotificationStatus.Failed;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        try
        {
            await sender.SendAsync(item, timeout.Token);
            return NotificationStatus.Sent;
        }
        catch (OperationCanceledException)
        {
            return NotificationStatus.Uncertain;
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Notification {NotificationId} via {Channel} failed with {ErrorType}",
                item.Id,
                item.Channel,
                exception.GetType().Name
            );

            return NotificationStatus.Failed;
        }
    }
}
