using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Repositories;

public interface ICustomerMessageRepository
{
    Task AddAsync(CustomerMessage message, CancellationToken cancellationToken);

    Task<(IReadOnlyList<CustomerMessage> Items, int TotalCount)> ListAsync(
        int offset,
        int pageSize,
        CancellationToken cancellationToken
    );
}
