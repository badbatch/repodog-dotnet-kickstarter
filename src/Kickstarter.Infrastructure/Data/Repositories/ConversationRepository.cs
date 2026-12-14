using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Repositories;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Kickstarter.Infrastructure.Data.Repositories;

public sealed class ConversationRepository(ApplicationDbContext db) : IConversationRepository
{
    public async Task AddAsync(Conversation conversation, CancellationToken cancellationToken)
    {
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Conversation?> FindAsync(
        Guid id,
        Guid? ownerId,
        bool includeMessages,
        CancellationToken cancellationToken
    )
    {
        IQueryable<Conversation> conversations = db.Conversations;

        if (includeMessages)
        {
            conversations = conversations.AsNoTracking().Include(conversation => conversation.Messages);
        }

        return conversations.SingleOrDefaultAsync(
            conversation => conversation.Id == id && (ownerId == null || conversation.CustomerId == ownerId),
            cancellationToken
        );
    }

    public Task<ConversationPage<ConversationSummary>> ListAsync(
        Guid ownerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    ) =>
        ListPageAsync(
            db.Conversations.Where(conversation => conversation.CustomerId == ownerId),
            conversation => new ConversationSummary(
                conversation.Id,
                conversation.Subject,
                conversation.Kind,
                conversation.Status,
                conversation.LastMessageAtUtc
            ),
            page,
            pageSize,
            cancellationToken
        );

    public Task<ConversationPage<AdminConversationSummary>> ListForAdminAsync(
        ConversationStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    ) =>
        ListPageAsync(
            db.Conversations.Where(conversation => status == null || conversation.Status == status),
            conversation => new AdminConversationSummary(
                conversation.Id,
                conversation.CustomerId,
                conversation.Kind,
                conversation.Email,
                conversation.Subject,
                conversation.Messages.OrderBy(message => message.Id).Select(message => message.Body).First(),
                conversation.Messages.OrderBy(message => message.Id).Select(message => message.SentAtUtc).First(),
                conversation.Status,
                conversation.LastMessageAtUtc,
                conversation.ResolvedByAdminId,
                conversation.ResolvedAtUtc,
                conversation.Version,
                conversation.RequestId == null && conversation.CorrelationId == null
                    ? null
                    : new ConversationMetadata(conversation.RequestId, conversation.CorrelationId)
            ),
            page,
            pageSize,
            cancellationToken
        );

    private static async Task<ConversationPage<T>> ListPageAsync<T>(
        IQueryable<Conversation> query,
        System.Linq.Expressions.Expression<Func<Conversation, T>> projection,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        var count = await query.CountAsync(cancellationToken);
        var offset = (long)(page - 1) * pageSize;

        if (offset >= count)
        {
            return new([], page, pageSize, count);
        }

        var items = await query
            .OrderByDescending(conversation => conversation.LastMessageAtUtc)
            .ThenByDescending(conversation => conversation.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(projection)
            .ToListAsync(cancellationToken);

        return new(items, page, pageSize, count);
    }

    public Task<string?> GetEmailAsync(Guid customerId, CancellationToken cancellationToken) =>
        db
            .Users.Where(user => user.Id == customerId)
            .Select(user => user.Email)
            .SingleOrDefaultAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
