using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Repositories;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Kickstarter.Infrastructure.Data.Repositories;

public sealed class CustomerAccessRepository(ApplicationDbContext db) : ICustomerAccessRepository
{
    public Task<AdminPage<ApplicationUser>> GetUsersAsync(
        AdminListRequest request,
        CustomerAccessStatus? accessStatus,
        CancellationToken cancellationToken
    )
    {
        var query = db.Users.AsNoTracking().AsQueryable();

        if (accessStatus is not null)
        {
            query = query.Where(user => user.AccessStatus == accessStatus);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            var searchId = Guid.TryParse(search, out var parsedId) ? parsedId : (Guid?)null;

            query = query.Where(user =>
                (user.Email != null && user.Email.Contains(search))
                || (user.UserName != null && user.UserName.Contains(search))
                || (searchId != null && user.Id == searchId)
            );

            return PageAsync(
                query
                    .OrderByDescending(user => user.Email == search)
                    .ThenBy(user => user.Email)
                    .ThenBy(user => user.Id),
                request,
                cancellationToken
            );
        }

        return PageAsync(query.OrderBy(user => user.Email).ThenBy(user => user.Id), request, cancellationToken);
    }

    public Task<ApplicationUser?> GetCustomerForAccessChangeAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.SingleOrDefaultAsync(user => user.Id == id, cancellationToken);

    public Task<bool> IsAdminAsync(Guid id, CancellationToken cancellationToken) =>
        db.UserRoles.AnyAsync(
            link => link.UserId == id && db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "ADMIN"),
            cancellationToken
        );

    public Task<CustomerAccessChange?> GetAccessChangeAsync(
        Guid id,
        Guid version,
        CancellationToken cancellationToken
    ) =>
        db
            .CustomerAccessChanges.AsNoTracking()
            .SingleOrDefaultAsync(change => change.CustomerId == id && change.Id == version, cancellationToken);

    public Task<AdminPage<CustomerAccessChange>> GetAccessHistoryAsync(
        Guid id,
        AdminListRequest request,
        CancellationToken cancellationToken
    ) =>
        PageAsync(
            db.CustomerAccessChanges.AsNoTracking()
                .Where(change => change.CustomerId == id)
                .OrderByDescending(change => change.Sequence),
            request,
            cancellationToken
        );

    public Task<ApplicationUser?> GetUserAsync(Guid id, CancellationToken cancellationToken)
    {
        return db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Id == id, cancellationToken);
    }

    public Task<bool> UserExistsAsync(Guid id, CancellationToken cancellationToken)
    {
        return db.Users.AnyAsync(user => user.Id == id, cancellationToken);
    }

    public async Task<bool> TrySaveChangeAsync(CustomerAccessChange change, CancellationToken cancellationToken)
    {
        db.CustomerAccessChanges.Add(change);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private static async Task<AdminPage<T>> PageAsync<T>(
        IOrderedQueryable<T> query,
        AdminListRequest request,
        CancellationToken cancellationToken
    )
    {
        var count = await query.CountAsync(cancellationToken);
        var offset = (long)(request.Page - 1) * request.PageSize;

        var items =
            offset >= count
                ? Array.Empty<T>()
                : await query.Skip((int)offset).Take(request.PageSize).ToArrayAsync(cancellationToken);

        return new(items, request.Page, request.PageSize, count);
    }
}
