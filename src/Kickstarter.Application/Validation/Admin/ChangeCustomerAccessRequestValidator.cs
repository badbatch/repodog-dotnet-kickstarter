using FluentValidation;
using Kickstarter.Application.Contracts.Admin;

namespace Kickstarter.Application.Validation.Admin;

public sealed class ChangeCustomerAccessRequestValidator : AbstractValidator<ChangeCustomerAccessRequest>
{
    public ChangeCustomerAccessRequestValidator()
    {
        RuleFor(request => request.Version).NotEmpty().WithMessage("Provide the current access version.");
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(1000);
    }
}
