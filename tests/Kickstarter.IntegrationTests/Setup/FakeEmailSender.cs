using System.Collections.Concurrent;
using Kickstarter.Application.Users;

namespace Kickstarter.IntegrationTests.Setup;

internal sealed record SentMessage(string Recipient, string Subject, string TextBody);

internal sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<SentMessage> _messages = new();

    public bool FailDelivery { get; set; }

    public IReadOnlyCollection<SentMessage> Messages => _messages.ToArray();

    public Task SendAsync(
        string recipient,
        string subject,
        string textBody,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (FailDelivery)
        {
            throw new System.Net.Mail.SmtpException("Test delivery failure.");
        }

        _messages.Enqueue(new SentMessage(recipient, subject, textBody));
        return Task.CompletedTask;
    }
}
