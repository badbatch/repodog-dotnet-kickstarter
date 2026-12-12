using FluentValidation;
using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Validation.Messages;

public sealed class SubmitCustomerMessageRequestValidator : AbstractValidator<SubmitCustomerMessageRequest>
{
    public SubmitCustomerMessageRequestValidator()
    {
        RuleFor(message => message.Email).NotEmpty().MaximumLength(254).EmailAddress();
        RuleFor(message => message.Subject).NotEmpty().MaximumLength(160);
        RuleFor(message => message.Body).NotEmpty().MaximumLength(4000);
        RuleFor(message => message.Metadata).SetValidator(new CustomerMessageMetadataValidator());
    }

    private sealed class CustomerMessageMetadataValidator : AbstractValidator<CustomerMessageMetadata?>
    {
        public CustomerMessageMetadataValidator()
        {
            RuleFor(metadata => metadata == null ? null : metadata.RequestId)
                .MaximumLength(CustomerMessage.DiagnosticIdMaxLength)
                .OverridePropertyName(nameof(CustomerMessageMetadata.RequestId));

            RuleFor(metadata => metadata == null ? null : metadata.CorrelationId)
                .MaximumLength(CustomerMessage.DiagnosticIdMaxLength)
                .OverridePropertyName(nameof(CustomerMessageMetadata.CorrelationId));
        }
    }
}
