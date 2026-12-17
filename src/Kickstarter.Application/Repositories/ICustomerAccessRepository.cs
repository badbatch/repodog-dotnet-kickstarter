using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Repositories;

public interface ICustomerAccessRepository
{
    Task<AdminPage<ApplicationUser>> GetUsersAsync(
        AdminListRequest request,
        CustomerAccessStatus? accessStatus,
        CancellationToken cancellationToken
    );

    Task<ApplicationUser?> GetCustomerForAccessChangeAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> IsAdminAsync(Guid id, CancellationToken cancellationToken);

    Task<CustomerAccessChange?> GetAccessChangeAsync(Guid id, Guid version, CancellationToken cancellationToken);

    Task<AdminPage<CustomerAccessChange>> GetAccessHistoryAsync(
        Guid id,
        AdminListRequest request,
        CancellationToken cancellationToken
    );

    Task<ApplicationUser?> GetUserAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> UserExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> TrySaveChangeAsync(CustomerAccessChange change, CancellationToken cancellationToken);
}
