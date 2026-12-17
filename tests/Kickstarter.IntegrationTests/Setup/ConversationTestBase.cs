using System.Net;
using System.Net.Http.Headers;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Users;
using Kickstarter.Infrastructure.Notifications;
using Kickstarter.TestCommon;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests.Setup;

public abstract class ConversationTestBase(SqlServerFixture fixture, ITestOutputHelper output)
    : BaseTest<Api.KickstarterApiClient>(fixture, output, static client => new Api.KickstarterApiClient(client))
{
    private protected FakeEmailSender EmailSender { get; } = new();

    protected override void SetupTestHostBuilder(IntegrationTestHostBuilder builder)
    {
        builder
            .WithFakeEmailSender(EmailSender)
            .WithConfigureServices(services =>
            {
                // Run batches explicitly so the hosted timer cannot race the test.
                var worker = services.Single(service =>
                    service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(NotificationWorker)
                );

                services.Remove(worker);
            });
    }

    protected Task ProcessNotificationsAsync(CancellationToken token) =>
        WithServicesAsync(services => services.GetRequiredService<NotificationProcessor>().ProcessBatchAsync(token));

    protected sealed record ThreadState(Account Customer, Account Admin, Guid Id, Guid Version);

    protected async Task<ThreadState> StartContactConversationAsync(CancellationToken token)
    {
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);
        Authenticate(customer);
        var receipt = await ApiClient.StartContactConversationAsync(CreateRequest("Question"), token);
        var id = receipt.Id.ShouldNotBeNull();
        Authenticate(admin);
        var initial = await ApiClient.GetAdminConversationAsync(id, token);
        return new(customer, admin, id, initial.Version.ShouldNotBeNull());
    }

    protected async Task<ThreadState> ReplyAsAdminAsync(ThreadState thread, CancellationToken token)
    {
        Authenticate(thread.Admin);

        var reply = await ApiClient.SendAdminConversationMessageAsync(
            thread.Id,
            new Api.SendConversationMessageRequest { Body = "Answer", Version = thread.Version },
            token
        );

        return thread with
        {
            Version = reply.Version.ShouldNotBeNull(),
        };
    }

    protected async Task<ThreadState> CreateAnsweredConversationAsync(CancellationToken token) =>
        await ReplyAsAdminAsync(await StartContactConversationAsync(token), token);

    protected static Api.StartConversationRequest CreateRequest(string body) =>
        new()
        {
            Email = "contact@example.test",
            Subject = " Need help ",
            Body = body,
        };

    protected void Authenticate(Account account)
    {
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", account.AccessToken);
    }

    protected async Task<Account> RegisterAndSignInAsync(bool admin)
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

    protected sealed record Account(Guid Id, string Email, string AccessToken);

    private sealed record BearerTokens(string AccessToken);
}
