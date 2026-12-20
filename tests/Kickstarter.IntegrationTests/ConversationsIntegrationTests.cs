using System.Net;
using Kickstarter.Api.Authorization;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class ConversationsIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : ConversationTestBase(fixture, output)
{
    [Theory]
    [InlineData(Api.ConversationKind.Contact, false)]
    [InlineData(Api.ConversationKind.BugReport, true)]
    public async Task GivenStartConversation_WhenSubmitted_ThenListItForAdmins(
        Api.ConversationKind kind,
        bool includeMetadata
    )
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);
        var request = CreateRequest(" I have a question. ");

        request.Metadata = includeMetadata
            ? new Api.ConversationMetadata { RequestId = "frontend-request-42", CorrelationId = "bff-correlation-7" }
            : null;

        // Act
        Authenticate(customer);

        var receipt = kind switch
        {
            Api.ConversationKind.Contact => await ApiClient.StartContactConversationAsync(request, token),
            Api.ConversationKind.BugReport => await ApiClient.StartBugReportConversationAsync(request, token),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        var forbidden = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.GetAdminConversationsAsync(null, null, null, token)
        );

        Authenticate(admin);
        var me = await ApiClient.GetCurrentUserAsync(token);
        var page = await ApiClient.GetAdminConversationsAsync(null, null, 1, token);

        // Assert
        forbidden.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
        me.Policies.ShouldNotBeNull().ShouldContain(AuthorizationPolicies.AdminAccess);
        page.PageSize.ShouldBe(1);
        var conversation = page.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        conversation.Id.ShouldBe(receipt.Id.ShouldNotBeNull());
        conversation.CustomerId.ShouldBe(customer.Id);
        conversation.Kind.ShouldBe(kind);
        conversation.Email.ShouldBe(request.Email);
        conversation.Subject.ShouldBe("Need help");
        conversation.Body.ShouldBe("I have a question.");
        conversation.Metadata?.RequestId.ShouldBe(request.Metadata?.RequestId);
        conversation.Metadata?.CorrelationId.ShouldBe(request.Metadata?.CorrelationId);
        (conversation.Metadata is not null).ShouldBe(includeMetadata);
    }

    [Fact]
    public async Task GivenSendConversationMessage_WhenBodyIsInvalid_ThenRejectCustomerAndAdminMessages()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);
        var id = Guid.NewGuid();
        var blank = new Api.SendConversationMessageRequest { Body = " ", Version = Guid.NewGuid() };
        var tooLong = new Api.SendConversationMessageRequest { Body = new string('a', 4001), Version = Guid.NewGuid() };

        // Act
        Authenticate(customer);

        var customerError = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.SendMyConversationMessageAsync(id, blank, token)
        );

        Authenticate(admin);

        var adminError = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.SendAdminConversationMessageAsync(id, tooLong, token)
        );

        // Assert
        customerError.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
        adminError.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
        customerError.Response.ShouldNotBeNull().ShouldContain("Body");
        adminError.Response.ShouldNotBeNull().ShouldContain("Body");
    }

    [Fact]
    public async Task GivenConversations_WhenAnonymous_ThenReturnUnauthorized()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var request = CreateRequest("Question");

        // Act
        var submitted = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.StartContactConversationAsync(request, token)
        );

        var listed = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.GetAdminConversationsAsync(null, null, null, token)
        );

        // Assert
        submitted.StatusCode.ShouldBe((int)HttpStatusCode.Unauthorized);
        listed.StatusCode.ShouldBe((int)HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GivenStartConversation_WhenBodyIsBlankOrMetadataTooLong_ThenReturnBadRequest()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        Authenticate(await RegisterAndSignInAsync(false));
        var invalid = CreateRequest("Question");
        invalid.Metadata = new Api.ConversationMetadata { RequestId = new string('x', 257) };

        // Act
        var blank = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.StartContactConversationAsync(CreateRequest(" "), token)
        );

        var tooLong = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.StartBugReportConversationAsync(invalid, token)
        );

        // Assert
        blank.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
        tooLong.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenConversation_WhenAnotherCustomerRequestsAccess_ThenHideItAndForbidAdminActions()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var owner = await RegisterAndSignInAsync(false);
        var other = await RegisterAndSignInAsync(false);
        Authenticate(owner);
        var receipt = await ApiClient.StartContactConversationAsync(CreateRequest("Question"), token);
        var id = receipt.Id.ShouldNotBeNull();
        var thread = await ApiClient.GetMyConversationAsync(id, token);
        var message = new Api.SendConversationMessageRequest { Body = "Answer", Version = thread.Version };

        // Act
        Authenticate(other);
        var page = await ApiClient.ListMyConversationsAsync(null, null, token);
        var read = await Should.ThrowAsync<Api.ApiException>(() => ApiClient.GetMyConversationAsync(id, token));

        var send = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.SendMyConversationMessageAsync(id, message, token)
        );

        var impersonate = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.SendAdminConversationMessageAsync(id, message, token)
        );

        var resolve = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.ResolveAdminConversationAsync(id, new Api.ResolveRequest { Version = thread.Version }, token)
        );

        // Assert
        page.Items.ShouldNotBeNull().ShouldBeEmpty();
        read.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
        send.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
        impersonate.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
        resolve.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
        EmailSender.Messages.ShouldBeEmpty();
    }

    [Fact]
    public async Task GivenSendAdminConversationMessage_WhenAdminReplies_ThenAwaitCustomer()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await StartContactConversationAsync(token);

        // Act
        await ReplyAsAdminAsync(thread, token);

        // Assert
        var updated = await ApiClient.GetAdminConversationAsync(thread.Id, token);
        updated.Conversation.ShouldNotBeNull().Status.ShouldBe(Api.ConversationStatus.AwaitingCustomer);
    }

    [Fact]
    public async Task GivenGetMyConversation_WhenAdminHasReplied_ThenHideAdminIdentityAndDeliveryHistory()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateAnsweredConversationAsync(token);
        Authenticate(thread.Customer);

        // Act
        var mine = await ApiClient.GetMyConversationAsync(thread.Id, token);

        // Assert
        var answer = mine.Messages.ShouldNotBeNull().Last();
        answer.FromSupport.ShouldBe(true);
        answer.AdminId.ShouldBeNull();
        mine.Notifications.ShouldBeNull();
    }

    [Fact]
    public async Task GivenResolveAdminConversation_WhenVersionIsStale_ThenReturnConflict()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var original = await StartContactConversationAsync(token);
        await ReplyAsAdminAsync(original, token);

        // Act
        var stale = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.ResolveAdminConversationAsync(
                original.Id,
                new Api.ResolveRequest { Version = original.Version },
                token
            )
        );

        // Assert
        stale.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GivenGetAdminConversations_WhenResolved_ThenIdentifyTheResolvingAdmin()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateResolvedConversationAsync(token);

        // Act
        var resolved = await ApiClient.GetAdminConversationsAsync(Api.ConversationStatus.Resolved, null, null, token);

        // Assert
        resolved.Items.ShouldNotBeNull().ShouldHaveSingleItem().ResolvedByAdminId.ShouldBe(thread.Admin.Id);
    }

    [Fact]
    public async Task GivenSendMyConversationMessage_WhenConversationIsResolved_ThenReopenConversation()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateResolvedConversationAsync(token);
        Authenticate(thread.Customer);

        // Act
        await ApiClient.SendMyConversationMessageAsync(
            thread.Id,
            new Api.SendConversationMessageRequest { Body = "More help", Version = thread.Version },
            token
        );

        // Assert
        var mine = await ApiClient.ListMyConversationsAsync(null, null, token);
        var item = mine.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        item.Id.ShouldBe(thread.Id);
        item.Status.ShouldBe(Api.ConversationStatus.Open);
    }

    [Fact]
    public async Task GivenGetAdminConversation_WhenConversationIsReopened_ThenPreserveMessageHistory()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateReopenedConversationAsync(token);

        // Act
        var reopened = await ApiClient.GetAdminConversationAsync(thread.Id, token);

        // Assert
        var history = reopened.Messages.ShouldNotBeNull().ToArray();
        history.Select(entry => entry.Body).ShouldBe(["Question", "Answer", "More help"]);
        history[1].AdminId.ShouldBe(thread.Admin.Id);
        reopened.Notifications.ShouldNotBeNull().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task GivenGetAdminConversations_WhenConversationIsReopened_ThenClearResolutionDetails()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var thread = await CreateReopenedConversationAsync(token);

        // Act
        var inbox = await ApiClient.GetAdminConversationsAsync(Api.ConversationStatus.Open, null, null, token);

        // Assert
        var preview = inbox.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        preview.Id.ShouldBe(thread.Id);
        preview.Body.ShouldBe("Question");
        preview.ResolvedByAdminId.ShouldBeNull();
        preview.ResolvedAtUtc.ShouldBeNull();
    }

    private async Task<ThreadState> CreateResolvedConversationAsync(CancellationToken token)
    {
        var thread = await CreateAnsweredConversationAsync(token);

        var resolved = await ApiClient.ResolveAdminConversationAsync(
            thread.Id,
            new Api.ResolveRequest { Version = thread.Version },
            token
        );

        return thread with
        {
            Version = resolved.Version.ShouldNotBeNull(),
        };
    }

    private async Task<ThreadState> CreateReopenedConversationAsync(CancellationToken token)
    {
        var thread = await CreateResolvedConversationAsync(token);
        Authenticate(thread.Customer);

        var reply = await ApiClient.SendMyConversationMessageAsync(
            thread.Id,
            new Api.SendConversationMessageRequest { Body = "More help", Version = thread.Version },
            token
        );

        Authenticate(thread.Admin);
        return thread with { Version = reply.Version.ShouldNotBeNull() };
    }
}
