using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Repositories;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Conversations;

public sealed record ListMyConversations(Guid OwnerId, int Page, int PageSize)
    : IRequest<ConversationPage<ConversationSummary>>;

public sealed record GetAdminConversationsQuery(ConversationStatus? Status, int Page, int PageSize)
    : IRequest<ConversationPage<AdminConversationSummary>>;

public sealed class ListConversationsHandler(IConversationRepository repository)
    : IRequestHandler<ListMyConversations, ConversationPage<ConversationSummary>>,
        IRequestHandler<GetAdminConversationsQuery, ConversationPage<AdminConversationSummary>>
{
    public Task<ConversationPage<ConversationSummary>> Handle(
        ListMyConversations request,
        CancellationToken cancellationToken
    ) => repository.ListAsync(request.OwnerId, request.Page, request.PageSize, cancellationToken);

    public Task<ConversationPage<AdminConversationSummary>> Handle(
        GetAdminConversationsQuery request,
        CancellationToken cancellationToken
    ) => repository.ListForAdminAsync(request.Status, request.Page, request.PageSize, cancellationToken);
}
