using System.Net;
using System.Net.Http.Headers;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Users;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed partial class ConversationsIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : BaseTest<Api.KickstarterApiClient>(fixture, output, static client => new Api.KickstarterApiClient(client))
{
    private static readonly string[] ExpectedHistory = ["Question", "Answer", "More help"];
    private readonly FakeEmailSender _emailSender = new();

    protected override void SetupTestHostBuilder(IntegrationTestHostBuilder builder)
    {
        builder.WithFakeEmailSender(_emailSender);
    }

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
        _emailSender.Messages.ShouldBeEmpty();
    }

    [Fact]
    public async Task GivenConversation_WhenCustomerRepliesAfterResolution_ThenReopenWithHistory()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);
        Authenticate(customer);
        var receipt = await ApiClient.StartContactConversationAsync(CreateRequest("Question"), token);
        var id = receipt.Id.ShouldNotBeNull();
        Authenticate(admin);
        var initial = await ApiClient.GetAdminConversationAsync(id, token);
        var version = initial.Version.ShouldNotBeNull();

        // Act
        var answered = await ApiClient.SendAdminConversationMessageAsync(
            id,
            new Api.SendConversationMessageRequest { Body = "Answer", Version = version },
            token
        );

        var stale = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.ResolveAdminConversationAsync(id, new Api.ResolveRequest { Version = version }, token)
        );

        Authenticate(customer);
        var pending = await ApiClient.GetMyConversationAsync(id, token);
        Authenticate(admin);

        var closed = await ApiClient.ResolveAdminConversationAsync(
            id,
            new Api.ResolveRequest { Version = answered.Version.ShouldNotBeNull() },
            token
        );

        var resolved = await ApiClient.GetAdminConversationsAsync(Api.ConversationStatus.Resolved, null, null, token);

        Authenticate(customer);

        await ApiClient.SendMyConversationMessageAsync(
            id,
            new Api.SendConversationMessageRequest { Body = "More help", Version = closed.Version.ShouldNotBeNull() },
            token
        );

        var mine = await ApiClient.ListMyConversationsAsync(null, null, token);
        Authenticate(admin);
        var reopened = await ApiClient.GetAdminConversationAsync(id, token);
        var inbox = await ApiClient.GetAdminConversationsAsync(Api.ConversationStatus.Open, null, null, token);

        // Assert
        answered.NotificationSent.ShouldBe(true);
        var email = _emailSender.Messages.ShouldHaveSingleItem();
        email.Recipient.ShouldBe(customer.Email);
        email.TextBody.ShouldNotContain("Answer");
        stale.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
        pending.Conversation.ShouldNotBeNull().Status.ShouldBe(Api.ConversationStatus.AwaitingCustomer);
        var answer = pending.Messages.ShouldNotBeNull().Last();
        answer.FromSupport.ShouldBe(true);
        answer.AdminId.ShouldBeNull();
        resolved.Items.ShouldNotBeNull().ShouldHaveSingleItem().ResolvedByAdminId.ShouldBe(admin.Id);
        mine.Items.ShouldNotBeNull().ShouldHaveSingleItem().Id.ShouldBe(id);
        reopened.Conversation.ShouldNotBeNull().Status.ShouldBe(Api.ConversationStatus.Open);
        var history = reopened.Messages.ShouldNotBeNull().ToArray();
        history.Select(entry => entry.Body).ShouldBe(ExpectedHistory);
        history[1].AdminId.ShouldBe(admin.Id);
        var preview = inbox.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        preview.Body.ShouldBe("Question");
        preview.ResolvedByAdminId.ShouldBeNull();
        preview.ResolvedAtUtc.ShouldBeNull();
    }

    [Fact]
    public async Task GivenSendAdminConversationMessage_WhenEmailFails_ThenKeepTheMessageAndReportFailure()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);
        Authenticate(customer);
        var receipt = await ApiClient.StartContactConversationAsync(CreateRequest("Question"), token);
        var id = receipt.Id.ShouldNotBeNull();
        Authenticate(admin);
        var thread = await ApiClient.GetAdminConversationAsync(id, token);
        _emailSender.FailDelivery = true;

        // Act
        var result = await ApiClient.SendAdminConversationMessageAsync(
            id,
            new Api.SendConversationMessageRequest { Body = "Answer", Version = thread.Version },
            token
        );

        var saved = await ApiClient.GetAdminConversationAsync(id, token);

        // Assert
        result.NotificationSent.ShouldBe(false);
        saved.Messages.ShouldNotBeNull().Last().Body.ShouldBe("Answer");
        saved.Version.ShouldBe(result.Version.ShouldNotBeNull());
    }

    private static Api.StartConversationRequest CreateRequest(string body) =>
        new()
        {
            Email = "contact@example.test",
            Subject = " Need help ",
            Body = body,
        };

    private void Authenticate(Account account)
    {
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
    }

    private async Task<Account> RegisterAndSignInAsync(bool admin)
    {
        var token = TestContext.Current.CancellationToken;
        var email = $"conversation-{Guid.NewGuid():N}@example.test";
        const string password = "P@ssword12345";

        var user = await ApiClient.RegisterUserAsync(
            new Api.RegisterRequest
            {
                Email = email,
                Password = password,
                UserName = email,
            },
            token
        );

        var userId = user.Id.ShouldNotBeNull();

        if (admin)
        {
            await SetupDbContextAsync(async db =>
            {
                var role = await db.Roles.SingleAsync(role => role.Name == AuthorizationPolicies.AdminRole, token);
                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = userId, RoleId = role.Id });
                await db.SaveChangesAsync(token);
            });
        }

        // Identity writes bearer tokens at runtime. The generated login method returns no body.
        using var login = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password),
            token
        );

        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var tokens = await ReadFromJsonAsync<BearerTokens>(login);
        return new(userId, email, tokens.AccessToken);
    }

    private sealed record Account(Guid Id, string Email, string AccessToken);

    private sealed record BearerTokens(string AccessToken);
}
