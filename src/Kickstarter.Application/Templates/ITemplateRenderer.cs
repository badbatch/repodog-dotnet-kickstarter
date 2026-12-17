using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Templates;

public sealed record EmailTemplateModel(string? FirstName);

public sealed record PasswordResetModel(string ResetUrl);

public sealed record SupportConversationModel(string? FirstName);

public sealed record TemplateContent(string Subject, string Body);

public interface ITemplateRenderer
{
    TemplateContent RenderEmail(NotificationTemplate template, EmailTemplateModel model);
    TemplateContent RenderPasswordReset(PasswordResetModel model);
    TemplateContent RenderSupportConversation(SupportConversationModel model);
}
