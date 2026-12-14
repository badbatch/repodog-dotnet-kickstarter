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
) : IRequest<ApplicationResult<StartConversationReceipt>>;

public sealed class StartConversationHandler(IConversationRepository repository, TimeProvider timeProvider)
    : IRequestHandler<StartConversationCommand, ApplicationResult<StartConversationReceipt>>
{
    public async Task<ApplicationResult<StartConversationReceipt>> Handle(
        StartConversationCommand request,
        CancellationToken cancellationToken
    )
    {
        var conversation = request.Conversation.ToEntity(request.Kind, request.CustomerId, timeProvider.GetUtcNow());

        await repository.AddAsync(conversation, cancellationToken);

        return ApplicationResult<StartConversationReceipt>.Created(new StartConversationReceipt(conversation.Id));
    }
}
