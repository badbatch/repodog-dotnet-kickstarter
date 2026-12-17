using System.Net;
using Kickstarter.Application.Features.Conversations;
using Kickstarter.Application.Repositories;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class NotificationIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : ConversationTestBase(fixture, output)
{
    [Fact]
    public async Task GivenSendAdminConversationMessage_WhenSaved_ThenQueueOneEmailWithoutSendingIt()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await StartContactConversationAsync(token);

        // Act
        var receipt = await ApiClient.SendAdminConversationMessageAsync(
            thread.Id,
            new Api.SendConversationMessageRequest { Body = "Answer", Version = thread.Version },
            token
        );

        // Assert
        receipt.NotificationQueued.ShouldBe(true);
        var pending = await GetAttemptAsync(thread.Id, token);
        pending.Status.ShouldBe("pending");
        pending.Attempt.ShouldBe(1);
        pending.RequestedByAdminId.ShouldBe(thread.Admin.Id);
        EmailSender.Messages.ShouldBeEmpty();
    }

    [Fact]
    public async Task GivenProcessBatch_WhenSupportReplies_ThenNotifyTheAccountAddressWithoutTheMessage()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateAnsweredConversationAsync(token);

        // Act
        await ProcessNotificationsAsync(token);
        await ProcessNotificationsAsync(token);

        // Assert
        var email = EmailSender.Messages.ShouldHaveSingleItem();
        email.Recipient.ShouldBe(thread.Customer.Email);
        email.IsHtml.ShouldBeTrue();
        email.Subject.ShouldBe("New support message");
        email.TextBody.ShouldNotContain("Answer");
        (await GetAttemptAsync(thread.Id, token)).Status.ShouldBe("sent");
    }

    [Fact]
    public async Task GivenProcessBatch_WhenEmailFails_ThenKeepTheReplyAndRecordFailure()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateAnsweredConversationAsync(token);
        EmailSender.FailDelivery = true;

        // Act
        await ProcessNotificationsAsync(token);

        // Assert
        var saved = await ApiClient.GetAdminConversationAsync(thread.Id, token);
        saved.Messages.ShouldNotBeNull().Last().Body.ShouldBe("Answer");
        saved.Version.ShouldBe(thread.Version);
        saved.Notifications.ShouldNotBeNull().ShouldHaveSingleItem().Status.ShouldBe("failed");
    }

    [Fact]
    public async Task GivenRetryConversationNotification_WhenAnotherReplyExists_ThenKeepSeparateDeliveryHistories()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var (thread, deliveryId) = await CreateFailedDeliveryAsync(token);
        await ReplyAsAdminAsync(thread, token);

        // Act
        var retry = await ApiClient.RetryConversationNotificationAsync(thread.Id, deliveryId, 1, token);
        await ProcessNotificationsAsync(token);

        // Assert
        retry.Status.ShouldBe("pending");
        retry.Attempt.ShouldBe(2);
        retry.RequestedByAdminId.ShouldBe(thread.Admin.Id);
        var saved = await ApiClient.GetAdminConversationAsync(thread.Id, token);
        saved.Messages.ShouldNotBeNull().Count.ShouldBe(3);
        var history = saved.Notifications.ShouldNotBeNull();
        history.Where(item => item.DeliveryId == deliveryId).Select(item => item.Status).ShouldBe(["sent", "failed"]);
        history.Single(item => item.DeliveryId != deliveryId).Status.ShouldBe("sent");
        EmailSender.Messages.Count.ShouldBe(2);
    }

    [Fact]
    public async Task GivenRetryConversationNotification_WhenAlreadyRetried_ThenReturnConflict()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var (thread, deliveryId) = await CreateFailedDeliveryAsync(token);
        await ApiClient.RetryConversationNotificationAsync(thread.Id, deliveryId, 1, token);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.RetryConversationNotificationAsync(thread.Id, deliveryId, 1, token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GivenRetryConversationNotification_WhenCustomerRequestsRetry_ThenReturnForbidden()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var (thread, deliveryId) = await CreateFailedDeliveryAsync(token);
        Authenticate(thread.Customer);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.RetryConversationNotificationAsync(thread.Id, deliveryId, 1, token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenCreateSupportConversation_WhenCustomerReadsIt_ThenIdentifyTheSystemMessage()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAndSignInAsync(false);
        Authenticate(customer);
        var id = Guid.Empty;

        // Act
        await WithServicesAsync(async services =>
        {
            var factory = services.GetRequiredService<ConversationFactory>();
            var repository = services.GetRequiredService<IConversationRepository>();
            var db = services.GetRequiredService<Kickstarter.Infrastructure.Data.ApplicationDbContext>();
            var user = await db.Users.SingleAsync(item => item.Id == customer.Id, token);
            var conversation = factory.CreateSupportConversation(user);
            await repository.AddAsync(conversation, token);
            id = conversation.Id;
        });

        // Assert
        var thread = await ApiClient.GetMyConversationAsync(id, token);
        thread.Conversation.ShouldNotBeNull().Status.ShouldBe(Api.ConversationStatus.AwaitingCustomer);
        var message = thread.Messages.ShouldNotBeNull().ShouldHaveSingleItem();
        message.FromSupport.ShouldBe(true);
        message.IsSystem.ShouldBe(true);
        message.AdminId.ShouldBeNull();
    }

    private async Task<Api.NotificationAttemptResponse> GetAttemptAsync(Guid id, CancellationToken token) =>
        (await ApiClient.GetAdminConversationAsync(id, token)).Notifications.ShouldNotBeNull().ShouldHaveSingleItem();

    private async Task<(ThreadState Thread, Guid DeliveryId)> CreateFailedDeliveryAsync(CancellationToken token)
    {
        var thread = await CreateAnsweredConversationAsync(token);
        EmailSender.FailDelivery = true;
        await ProcessNotificationsAsync(token);
        EmailSender.FailDelivery = false;
        var failure = await GetAttemptAsync(thread.Id, token);
        failure.Status.ShouldBe("failed");
        return (thread, failure.DeliveryId.ShouldNotBeNull());
    }
}
