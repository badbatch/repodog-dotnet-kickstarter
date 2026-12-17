using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Templates;

public interface ITemplateProvider
{
    TemplateContent GetEmail(NotificationTemplate template);
    TemplateContent GetPasswordReset();
    TemplateContent GetSupportConversation();
}
