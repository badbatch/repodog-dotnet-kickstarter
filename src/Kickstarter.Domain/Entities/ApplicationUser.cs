using Kickstarter.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace Kickstarter.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>, IHasChangeHistory
{
    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public CustomerAccessStatus AccessStatus { get; private set; }
    public Guid AccessVersion { get; private set; } = Guid.NewGuid();

    public CustomerAccessChange BlockAccess(Guid adminId, string reason, DateTimeOffset now) =>
        ChangeAccess(CustomerAccessStatus.Blocked, adminId, reason, now);

    public CustomerAccessChange RestoreAccess(Guid adminId, string reason, DateTimeOffset now) =>
        ChangeAccess(CustomerAccessStatus.Active, adminId, reason, now);

    private CustomerAccessChange ChangeAccess(
        CustomerAccessStatus status,
        Guid adminId,
        string reason,
        DateTimeOffset now
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (AccessStatus == status || adminId == Id)
        {
            throw new InvalidOperationException("Invalid customer access change.");
        }

        var change = new CustomerAccessChange
        {
            Id = Guid.NewGuid(),
            CustomerId = Id,
            ChangedByAdminId = adminId,
            ChangedAtUtc = now,
            Status = status,
            PreviousStatus = AccessStatus,
            Reason = reason.Trim(),
        };

        AccessStatus = status;
        AccessVersion = change.Id;

        return change;
    }
}
