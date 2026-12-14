using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Conversations;

public sealed record StartConversationCommand(
    ConversationKind Kind,
    Guid CustomerId,
    StartConversationRequest Conversation
) : IRequest<ServiceResult<StartConversationReceipt>>;

public sealed class StartConversationHandler(IConversationRepository repository, TimeProvider timeProvider)
    : IRequestHandler<StartConversationCommand, ServiceResult<StartConversationReceipt>>
{
    public async Task<ServiceResult<StartConversationReceipt>> Handle(
        StartConversationCommand request,
        CancellationToken cancellationToken
    )
    {
        var conversation = request.Conversation.ToEntity(request.Kind, request.CustomerId, timeProvider.GetUtcNow());

        await repository.AddAsync(conversation, cancellationToken);

        return ServiceResult<StartConversationReceipt>.Created(new StartConversationReceipt(conversation.Id));
    }
}
