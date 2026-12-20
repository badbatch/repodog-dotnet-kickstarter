using FluentValidation;
using Kickstarter.Application.Contracts.Conversations;

namespace Kickstarter.Application.Validation.Conversations;

public sealed class SendConversationMessageRequestValidator : AbstractValidator<SendConversationMessageRequest>
{
    public SendConversationMessageRequestValidator()
    {
        RuleFor(message => message.Body).NotEmpty().MaximumLength(4000);
    }
}
