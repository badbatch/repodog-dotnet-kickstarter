namespace Kickstarter.Application.Users;

public interface IEmailSender
{
    Task SendAsync(string recipient, string subject, string textBody, CancellationToken cancellationToken = default) =>
        SendAsync(recipient, subject, textBody, isHtml: false, cancellationToken);

    Task SendAsync(string recipient, string subject, string body, bool isHtml, CancellationToken cancellationToken);
}
