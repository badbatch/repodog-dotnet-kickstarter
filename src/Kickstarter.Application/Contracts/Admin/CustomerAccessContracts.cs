using System.ComponentModel.DataAnnotations;
using Kickstarter.Domain.Enums;

namespace Kickstarter.Application.Contracts.Admin;

public sealed record ChangeCustomerAccessRequest([Required, StringLength(1000)] string Reason, Guid Version);

public sealed record CustomerAccessResponse(
    CustomerAccessStatus Status,
    Guid Version,
    string? Reason = null,
    DateTimeOffset? ChangedAtUtc = null,
    Guid? ChangedByAdminId = null
);

public sealed record CustomerAccessChangeResponse(
    Guid Id,
    Guid CustomerId,
    CustomerAccessStatus PreviousStatus,
    CustomerAccessStatus Status,
    string Reason,
    DateTimeOffset ChangedAtUtc,
    Guid ChangedByAdminId
);

public sealed record AdminPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public sealed record AdminListRequest(int Page, int PageSize, string? Search = null);

public sealed record AdminUserResponse(
    Guid Id,
    string? UserName,
    string? Email,
    bool EmailConfirmed,
    CustomerAccessResponse Access,
    string? FirstName = null,
    string? LastName = null
);
