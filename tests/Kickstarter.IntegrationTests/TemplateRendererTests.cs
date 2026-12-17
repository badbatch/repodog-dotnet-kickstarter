using Kickstarter.Application.Templates;
using Kickstarter.Domain.Entities;
using Kickstarter.Infrastructure.Templates;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class TemplateRendererTests
{
    private readonly TemplateRenderer _renderer = new(new EmbeddedTemplateProvider());

    [Fact]
    public void GivenRenderEmail_WhenNameContainsMarkup_ThenEscapeIt()
    {
        // Arrange
        var model = new EmailTemplateModel("<Alex> & Lee");

        // Act
        var email = _renderer.RenderEmail(NotificationTemplate.NewSupportMessage, model);

        // Assert
        email.Body.ShouldContain("Hi &lt;Alex&gt; &amp; Lee,");
    }

    [Fact]
    public void GivenRenderSupportConversation_WhenNameIsMissing_ThenUseDefaultGreeting()
    {
        // Arrange
        var model = new SupportConversationModel(null);

        // Act
        var message = _renderer.RenderSupportConversation(model);

        // Assert
        message.Body.ShouldStartWith("Hello,");
    }

    [Fact]
    public void GivenRenderPasswordReset_WhenLinkContainsQueryParameters_ThenKeepThePlainTextUrl()
    {
        // Arrange
        const string link = "https://example.test/reset?email=a%40b.test&token=a%2Bb";

        // Act
        var message = _renderer.RenderPasswordReset(new PasswordResetModel(link));

        // Assert
        message.Body.ShouldEndWith(link);
    }
}
