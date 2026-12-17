using Kickstarter.Application.Contracts.Admin;
using Kickstarter.Application.Features.CustomerAccess.Commands;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Notifications;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Application.Users;
using Kickstarter.Domain.Entities;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.CustomerAccess.Handlers;

public sealed class ChangeCustomerAccessHandler(
    ICustomerAccessRepository repository,
    IIdentityRepository identityRepository,
    INotificationService notifications,
    TimeProvider clock
)
    : IRequestHandler<BlockCustomerAccessCommand, ApplicationResult<CustomerAccessResponse>>,
        IRequestHandler<RestoreCustomerAccessCommand, ApplicationResult<CustomerAccessResponse>>
{
    private const string AccessConflictMessage = "Refresh the customer access status before changing it.";

    public Task<ApplicationResult<CustomerAccessResponse>> Handle(
        BlockCustomerAccessCommand command,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.CustomerId,
            command.AdminId,
            command.Request,
            CustomerAccessStatus.Blocked,
            cancellationToken
        );

    public Task<ApplicationResult<CustomerAccessResponse>> Handle(
        RestoreCustomerAccessCommand command,
        CancellationToken cancellationToken
    ) =>
        ChangeAsync(
            command.CustomerId,
            command.AdminId,
            command.Request,
            CustomerAccessStatus.Active,
            cancellationToken
        );

    private async Task<ApplicationResult<CustomerAccessResponse>> ChangeAsync(
        Guid customerId,
        Guid adminId,
        ChangeCustomerAccessRequest request,
        CustomerAccessStatus target,
        CancellationToken cancellationToken
    )
    {
        if (request.Version == Guid.Empty || string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 1000)
        {
            return ApplicationResult<CustomerAccessResponse>.ValidationError(
                "Provide the current access version and a reason of up to 1000 characters."
            );
        }

        var customer = await repository.GetCustomerForAccessChangeAsync(customerId, cancellationToken);

        if (customer is null)
        {
            return ApplicationResult<CustomerAccessResponse>.NotFound();
        }

        if (customerId == adminId || await repository.IsAdminAsync(customerId, cancellationToken))
        {
            return ApplicationResult<CustomerAccessResponse>.Forbidden("Only customer accounts can be managed here.");
        }

        if (customer.AccessVersion != request.Version || customer.AccessStatus == target)
        {
            return ApplicationResult<CustomerAccessResponse>.Conflict(AccessConflictMessage);
        }

        var now = clock.GetUtcNow();

        var change =
            target == CustomerAccessStatus.Blocked
                ? customer.BlockAccess(adminId, request.Reason, now)
                : customer.RestoreAccess(adminId, request.Reason, now);

        identityRepository.UpdateStampsForAccessChange(customer);

        notifications.QueueNotification(
            new CustomerAccessNotification
            {
                DeliveryId = change.Id,
                RequestedByAdminId = adminId,
                Channel = NotificationChannel.Email,
                Template =
                    target == CustomerAccessStatus.Blocked
                        ? NotificationTemplate.CustomerAccessBlocked
                        : NotificationTemplate.CustomerAccessRestored,
                Recipient = customer.Email ?? string.Empty,
                RecipientFirstName = customer.FirstName?.Trim(),
                RequestedAtUtc = now,
            }
        );

        if (!await repository.TrySaveChangeAsync(change, cancellationToken))
        {
            return ApplicationResult<CustomerAccessResponse>.Conflict(AccessConflictMessage);
        }

        return ApplicationResult<CustomerAccessResponse>.Success(customer.ToAccessResponse(change));
    }
}
