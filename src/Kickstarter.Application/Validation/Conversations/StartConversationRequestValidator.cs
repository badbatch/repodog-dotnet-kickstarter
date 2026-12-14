using FluentValidation;
using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Validation.Conversations;

public sealed class StartConversationRequestValidator : AbstractValidator<StartConversationRequest>
{
    public StartConversationRequestValidator()
    {
        RuleFor(message => message.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(message => message.Subject).NotEmpty().MaximumLength(160);
        RuleFor(message => message.Body).NotEmpty().MaximumLength(4000);
        RuleFor(message => message.Metadata).SetValidator(new ConversationMetadataValidator());
    }

    private sealed class ConversationMetadataValidator : AbstractValidator<ConversationMetadata?>
    {
        public ConversationMetadataValidator()
        {
            RuleFor(metadata => metadata == null ? null : metadata.RequestId)
                .MaximumLength(Conversation.DiagnosticIdMaxLength)
                .OverridePropertyName(nameof(ConversationMetadata.RequestId));

            RuleFor(metadata => metadata == null ? null : metadata.CorrelationId)
                .MaximumLength(Conversation.DiagnosticIdMaxLength)
                .OverridePropertyName(nameof(ConversationMetadata.CorrelationId));
        }
    }
}
