using System.Collections.Concurrent;
using Kickstarter.Application.Templates;
using Kickstarter.Domain.Entities;
using Scriban;
using Scriban.Runtime;

namespace Kickstarter.Infrastructure.Templates;

public sealed class TemplateRenderer(ITemplateProvider provider) : ITemplateRenderer
{
    private readonly ConcurrentDictionary<NotificationTemplate, CompiledTemplate> _emails = new();
    private readonly Lazy<CompiledTemplate> _passwordReset = new(() => Compile(provider.GetPasswordReset()));
    private readonly Lazy<CompiledTemplate> _support = new(() => Compile(provider.GetSupportConversation()));

    public TemplateContent RenderEmail(NotificationTemplate template, EmailTemplateModel model) =>
        Render(_emails.GetOrAdd(template, key => Compile(provider.GetEmail(key))), model);

    public TemplateContent RenderPasswordReset(PasswordResetModel model) => Render(_passwordReset.Value, model);

    public TemplateContent RenderSupportConversation(SupportConversationModel model) => Render(_support.Value, model);

    private static TemplateContent Render(CompiledTemplate content, object model)
    {
        var globals = new ScriptObject();
        globals.Import(model);
        var context = new TemplateContext { StrictVariables = true };
        context.PushGlobal(globals);
        return new TemplateContent(content.Subject.Render(context), content.Body.Render(context));
    }

    private sealed record CompiledTemplate(Template Subject, Template Body);

    private static CompiledTemplate Compile(TemplateContent content) =>
        new(Parse(content.Subject), Parse(content.Body));

    private static Template Parse(string source)
    {
        var template = Template.Parse(source);

        if (template.HasErrors)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, template.Messages));
        }

        return template;
    }
}
