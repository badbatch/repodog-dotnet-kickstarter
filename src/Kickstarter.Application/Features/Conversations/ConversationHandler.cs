using System.Net.Mail;
using Kickstarter.Application.Contracts.Conversations;
using Kickstarter.Application.Mapping;
using Kickstarter.Application.Repositories;
using Kickstarter.Application.Results;
using Kickstarter.Application.Users;
using Kickstarter.Domain.Enums;
using MediatR;

namespace Kickstarter.Application.Features.Conversations;

public sealed record ReadConversation(Guid Id, Guid? OwnerId) : IRequest<ApplicationResult<ConversationResponse>>;

public sealed record SendConversationMessage(
    Guid Id,
    Guid ActorId,
    bool IsAdmin,
    SendConversationMessageRequest Request
) : IRequest<ApplicationResult<ConversationReceipt>>;

public sealed record ResolveConversation(Guid Id, Guid AdminId, Guid Version)
    : IRequest<ApplicationResult<ConversationReceipt>>;

public sealed class ConversationHandler(
    IConversationRepository repository,
    TimeProvider clock,
    IEmailSender emailSender
)
    : IRequestHandler<ReadConversation, ApplicationResult<ConversationResponse>>,
        IRequestHandler<SendConversationMessage, ApplicationResult<ConversationReceipt>>,
        IRequestHandler<ResolveConversation, ApplicationResult<ConversationReceipt>>
{
    public async Task<ApplicationResult<ConversationResponse>> Handle(
        ReadConversation request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(request.Id, request.OwnerId, true, cancellationToken);

        return conversation is null
            ? ApplicationResult<ConversationResponse>.NotFound()
            : ApplicationResult<ConversationResponse>.Success(conversation.ToResponse(request.OwnerId is null));
    }

    public async Task<ApplicationResult<ConversationReceipt>> Handle(
        SendConversationMessage request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(
            request.Id,
            request.IsAdmin ? null : request.ActorId,
            false,
            cancellationToken
        );

        if (conversation is null)
        {
            return ApplicationResult<ConversationReceipt>.NotFound();
        }

        if (conversation.Version != request.Request.Version)
        {
            return StaleConversation();
        }

        conversation.AddMessage(request.Request.Body, request.IsAdmin ? request.ActorId : null, clock.GetUtcNow());
        var email = request.IsAdmin ? await repository.GetEmailAsync(conversation.CustomerId, cancellationToken) : null;
        await repository.SaveAsync(cancellationToken);
        bool? sent = request.IsAdmin ? await NotifyAsync(email, cancellationToken) : null;
        return ApplicationResult<ConversationReceipt>.Success(new(conversation.Id, conversation.Version, sent));
    }

    public async Task<ApplicationResult<ConversationReceipt>> Handle(
        ResolveConversation request,
        CancellationToken cancellationToken
    )
    {
        var conversation = await repository.FindAsync(request.Id, null, false, cancellationToken);

        if (conversation is null)
        {
            return ApplicationResult<ConversationReceipt>.NotFound();
        }

        if (conversation.Version != request.Version || conversation.Status == ConversationStatus.Resolved)
        {
            return StaleConversation();
        }

        conversation.Resolve(request.AdminId, clock.GetUtcNow());
        await repository.SaveAsync(cancellationToken);
        return ApplicationResult<ConversationReceipt>.Success(new(conversation.Id, conversation.Version, null));
    }

    private static ApplicationResult<ConversationReceipt> StaleConversation() =>
        ApplicationResult<ConversationReceipt>.Conflict("Refresh the conversation before continuing.");

    private async Task<bool> NotifyAsync(string? email, CancellationToken cancellationToken)
    {
        if (!MailAddress.TryCreate(email, out _))
        {
            return false;
        }

        // The conversation is already stored. Report delivery failure without encouraging duplicate replies.
        try
        {
            await emailSender.SendAsync(
                email,
                "New support message",
                "You have a new message from the support team. Please do not reply to this email.",
                cancellationToken
            );

            return true;
        }
        catch (Exception exception)
            when (exception is SmtpException or InvalidOperationException or FormatException or IOException)
        {
            return false;
        }
    }
}
