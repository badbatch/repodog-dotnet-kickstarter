using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Domain.Entities;

namespace Kickstarter.Application.Mapping;

public static class CustomerAccessMappings
{
    extension(ApplicationUser user)
    {
        public CustomerAccessResponse ToAccessResponse(CustomerAccessChange? change) =>
            new(user.AccessStatus, user.AccessVersion, change?.Reason, change?.ChangedAtUtc, change?.ChangedByAdminId);

        public AdminUserResponse ToAdminResponse(CustomerAccessChange? change = null) =>
            new(
                user.Id,
                user.UserName,
                user.Email,
                user.EmailConfirmed,
                user.ToAccessResponse(change),
                user.FirstName,
                user.LastName
            );
    }

    extension(CustomerAccessChange change)
    {
        public CustomerAccessChangeResponse ToResponse() =>
            new(
                change.Id,
                change.CustomerId,
                change.PreviousStatus,
                change.Status,
                change.Reason,
                change.ChangedAtUtc,
                change.ChangedByAdminId
            );
    }
}
