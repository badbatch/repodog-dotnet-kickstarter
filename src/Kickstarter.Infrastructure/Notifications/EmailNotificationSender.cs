using System.Net.Mail;
using Kickstarter.Application.Templates;
using Kickstarter.Application.Users;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Infrastructure.Notifications;

public sealed class EmailNotificationSender(IEmailSender emailSender, ITemplateRenderer renderer) : INotificationSender
{
    public NotificationChannel Channel => NotificationChannel.Email;

    public Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        if (!MailAddress.TryCreate(notification.Recipient, out _))
        {
            throw new FormatException("Invalid notification email address.");
        }

        var email = renderer.RenderEmail(
            notification.Template,
            new EmailTemplateModel(notification.RecipientFirstName)
        );

        return emailSender.SendAsync(
            notification.Recipient,
            email.Subject,
            email.Body,
            isHtml: true,
            cancellationToken
        );
    }
}
