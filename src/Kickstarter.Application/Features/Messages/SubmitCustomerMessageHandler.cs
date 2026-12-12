using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Messages;

public sealed record SubmitCustomerMessageCommand(
    CustomerMessageKind Kind,
    Guid? CustomerId,
    SubmitCustomerMessageRequest Message
) : IRequest<ServiceResult<CustomerMessageReceipt>>;

public sealed class SubmitCustomerMessageHandler(ICustomerMessageRepository repository, TimeProvider timeProvider)
    : IRequestHandler<SubmitCustomerMessageCommand, ServiceResult<CustomerMessageReceipt>>
{
    public async Task<ServiceResult<CustomerMessageReceipt>> Handle(
        SubmitCustomerMessageCommand request,
        CancellationToken cancellationToken
    )
    {
        var message = request.Message.ToEntity(request.Kind, request.CustomerId, timeProvider.GetUtcNow());

        await repository.AddAsync(message, cancellationToken);

        return ServiceResult<CustomerMessageReceipt>.Created(new CustomerMessageReceipt(message.Id));
    }
}
