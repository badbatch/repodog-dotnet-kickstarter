using Kickstarter.Application.Features.Users.Commands;
using Kickstarter.Application.Results;
using Kickstarter.Application.Templates;
using Kickstarter.Application.Users;
using MediatR;
using Microsoft.Extensions.Options;

namespace Kickstarter.Application.Features.Users.Handlers;

public sealed class ForgotPasswordHandler(
    IIdentityRepository identityRepository,
    IEmailSender emailSender,
    ITemplateRenderer renderer,
    IOptions<AccountRecoveryOptions> options,
    ILogger<ForgotPasswordHandler> logger
) : IRequestHandler<ForgotPasswordCommand, ApplicationResult>
{
    public async Task<ApplicationResult> Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var reset = await identityRepository.GeneratePasswordResetTokenAsync(request.Email.Trim(), cancellationToken);

        if (reset is not null)
        {
            var resetUrl = BuildResetUrl(options.Value.PasswordResetUrl, reset.Value.Email, reset.Value.Token);

            try
            {
                var email = renderer.RenderPasswordReset(new PasswordResetModel(resetUrl));
                await emailSender.SendAsync(reset.Value.Email, email.Subject, email.Body, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Could not send a password reset message");
            }
        }

        return ApplicationResult.NoContent();
    }

    private static string BuildResetUrl(string configuredUrl, string email, string token)
    {
        var builder = new UriBuilder(configuredUrl);
        var query = new Dictionary<string, string> { ["email"] = email, ["token"] = token };

        builder.Query = string.Join(
            "&",
            query.Select(item => $"{Uri.EscapeDataString(item.Key)}={Uri.EscapeDataString(item.Value)}")
        );

        return builder.Uri.ToString();
    }
}
