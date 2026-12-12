using Kickstarter.Application.Repositories;
using Kickstarter.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kickstarter.Infrastructure.Data.Repositories;

public sealed class CustomerMessageRepository(ApplicationDbContext db) : ICustomerMessageRepository
{
    public async Task AddAsync(CustomerMessage message, CancellationToken cancellationToken)
    {
        db.CustomerMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<CustomerMessage> Items, int TotalCount)> ListAsync(
        int offset,
        int pageSize,
        CancellationToken cancellationToken
    )
    {
        var query = db.CustomerMessages.AsNoTracking();
        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(message => message.ReceivedAtUtc)
            .ThenByDescending(message => message.Id)
            .Skip(offset)
            .Take(pageSize)
            .ToArrayAsync(cancellationToken);

        return (items, totalCount);
    }
}
