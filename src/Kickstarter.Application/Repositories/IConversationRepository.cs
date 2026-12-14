using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Repositories;

public interface IConversationRepository
{
    Task AddAsync(Conversation conversation, CancellationToken cancellationToken);
    Task<Conversation?> FindAsync(Guid id, Guid? ownerId, bool includeMessages, CancellationToken cancellationToken);

    Task<ConversationPage<ConversationSummary>> ListAsync(
        Guid ownerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    );

    Task<ConversationPage<AdminConversationSummary>> ListForAdminAsync(
        ConversationStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    );

    Task<string?> GetEmailAsync(Guid customerId, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
