using Kickstarter.Application.Templates;
using Kickstarter.Domain.Entities;

namespace Kickstarter.Infrastructure.Templates;

public sealed class EmbeddedTemplateProvider : ITemplateProvider
{
    public TemplateContent GetEmail(NotificationTemplate template) => Load($"Emails.{template}", "Body.html");

    public TemplateContent GetPasswordReset() => Load("Emails.PasswordReset", "Body.txt");

    public TemplateContent GetSupportConversation() => Load("Conversations.Support", "Body.txt");

    private static TemplateContent Load(string folder, string bodyFile) =>
        new(Read($"{folder}.Subject.txt"), Read($"{folder}.{bodyFile}"));

    private static string Read(string file)
    {
        var type = typeof(EmbeddedTemplateProvider);

        using var stream =
            type.Assembly.GetManifestResourceStream(type, file)
            ?? throw new InvalidOperationException($"Missing embedded template {file}.");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim();
    }
}
