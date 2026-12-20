using System.Net;
using System.Net.Http.Headers;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Users;
using Kickstarter.Infrastructure.Notifications;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class CustomerAccessIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : BaseTest<Api.KickstarterApiClient>(fixture, output, static client => new Api.KickstarterApiClient(client))
{
    private const string Password = "P@ssword12345";
    private const string Reason = "Private investigation note";
    private readonly FakeEmailSender _sender = new();

    protected override void SetupTestHostBuilder(IntegrationTestHostBuilder builder)
    {
        builder
            .WithFakeEmailSender(_sender)
            .WithConfigureServices(services =>
            {
                var worker = services.Single(service =>
                    service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(NotificationWorker)
                );

                services.Remove(worker);
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenGetCurrentUser_WhenAccessWasBlocked_ThenRejectPreviouslyIssuedToken(bool restored)
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        if (restored)
        {
            await RestoreAsync(state, token);
        }

        Authenticate(state.Customer);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() => ApiClient.GetCurrentUserAsync(token));

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenRefreshUserToken_WhenAccessWasBlocked_ThenRejectOldRefreshToken(bool restored)
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        if (restored)
        {
            await RestoreAsync(state, token);
        }

        TestClient.DefaultRequestHeaders.Authorization = null;

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.RefreshUserTokenAsync(
                new Api.RefreshTokenRequest { RefreshToken = state.Customer.Tokens.RefreshToken },
                token
            )
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GivenRestoreCustomerAccess_WhenVersionIsEmptyAndReasonIsTooLong_ThenReturnBothErrors()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        Authenticate(await RegisterAsync(true, token));
        var request = Request(Guid.Empty, new string('a', 1001));

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.RestoreCustomerAccessAsync(Guid.NewGuid(), request, token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
        var response = error.Response.ShouldNotBeNull();
        response.ShouldContain("Version");
        response.ShouldContain("Reason");
    }

    [Fact]
    public async Task GivenLoginUser_WhenBlocked_ThenRejectValidCredentials()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);
        TestClient.DefaultRequestHeaders.Authorization = null;

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.LoginUserAsync(new Api.LoginRequest { Email = state.Customer.Email, Password = Password }, token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GivenRestoreCustomerAccess_WhenRestored_ThenAllowFreshLogin()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        // Act
        var restored = await RestoreAsync(state, token);

        // Assert
        restored.Status.ShouldBe(Api.CustomerAccessStatus.Active);
        var fresh = await LoginAsync(state.Customer.Email, token);
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", fresh.AccessToken);
        (await ApiClient.GetCurrentUserAsync(token)).Id.ShouldBe(state.Customer.Id);
    }

    [Fact]
    public async Task GivenSaveChangesAsync_WhenCustomerAccessChangeIsInserted_ThenPopulateAndPersistGeneratedSequence()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAsync(false, token);
        var admin = await RegisterAsync(true, token);

        await SetupDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(item => item.Id == customer.Id, token);
            var change = user.BlockAccess(admin.Id, Reason, DateTimeOffset.UtcNow);
            db.CustomerAccessChanges.Add(change);
            change.Sequence.ShouldBe(0L);

            // Act
            await db.SaveChangesAsync(token);

            // Assert
            change.Sequence.ShouldBeGreaterThan(0L);
            var stored = await db.CustomerAccessChanges.AsNoTracking().SingleAsync(item => item.Id == change.Id, token);
            stored.Sequence.ShouldBe(change.Sequence);
        });
    }

    [Fact]
    public async Task GivenGetCustomerAccessHistory_WhenAccessChanges_ThenReturnAnOrderedAuditTrail()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);
        var restored = await RestoreAsync(state, token);

        // Act
        var first = await ApiClient.GetCustomerAccessHistoryAsync(state.Customer.Id, 1, 1, token);
        var second = await ApiClient.GetCustomerAccessHistoryAsync(state.Customer.Id, 2, 1, token);

        // Assert
        first.TotalCount.ShouldBe(2);
        var newest = first.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        newest.Id.ShouldBe(restored.Version);
        newest.Status.ShouldBe(Api.CustomerAccessStatus.Active);
        newest.PreviousStatus.ShouldBe(Api.CustomerAccessStatus.Blocked);
        newest.Reason.ShouldBe("Reviewed");
        newest.ChangedByAdminId.ShouldBe(state.Admin.Id);
        var original = second.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        original.Id.ShouldBe(state.Version);
        original.Reason.ShouldBe(Reason);
        original.Status.ShouldBe(Api.CustomerAccessStatus.Blocked);
        original.ChangedAtUtc.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenGetAdminUsers_WhenFilteredByAccess_ThenOnlyReturnMatchingCustomers()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        // Act
        var page = await ApiClient.GetAdminUsersAsync(1, 25, null, Api.CustomerAccessStatus.Blocked, token);
        var details = await ApiClient.GetAdminUserByIdAsync(state.Customer.Id, token);

        // Assert
        var row = page.Items.ShouldNotBeNull().ShouldHaveSingleItem();
        row.Id.ShouldBe(state.Customer.Id);
        row.Access.ShouldNotBeNull().Status.ShouldBe(Api.CustomerAccessStatus.Blocked);
        row.Access.Reason.ShouldBeNull();
        details.Access.ShouldNotBeNull().Version.ShouldBe(state.Version);
        details.Access.Reason.ShouldBe(Reason);
        details.Access.ChangedByAdminId.ShouldBe(state.Admin.Id);
    }

    [Fact]
    public async Task GivenGetCustomerAccessHistory_WhenCustomerRequestsTheirOwnHistory_ThenForbidAccess()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var customer = await RegisterAsync(false, token);
        Authenticate(customer);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.GetCustomerAccessHistoryAsync(customer.Id, 1, 25, token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenProcessBatch_WhenAccessChanges_ThenNotifyCustomerWithoutPrivateReasons()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);
        await RestoreAsync(state, token);

        // Act
        await WithServicesAsync(services =>
            services.GetRequiredService<NotificationProcessor>().ProcessBatchAsync(token)
        );

        // Assert
        _sender.Messages.Count.ShouldBe(2);

        _sender.Messages.ShouldAllBe(message =>
            message.Recipient == state.Customer.Email
            && !message.TextBody.Contains(Reason)
            && !message.TextBody.Contains("Reviewed")
        );

        _sender.Messages.ShouldContain(message => message.TextBody.Contains("blocked"));
        _sender.Messages.ShouldContain(message => message.TextBody.Contains("restored"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenBlockCustomerAccess_WhenTargetIsAnAdmin_ThenReturnForbidden(bool self)
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var actor = await RegisterAsync(true, token);
        var target = self ? actor : await RegisterAsync(true, token);
        Authenticate(actor);
        var access = (await ApiClient.GetAdminUserByIdAsync(target.Id, token)).Access.ShouldNotBeNull();

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.BlockCustomerAccessAsync(target.Id, Request(access.Version), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenBlockCustomerAccess_WhenCallerIsCustomer_ThenReturnForbidden()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var actor = await RegisterAsync(false, token);
        Authenticate(actor);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.BlockCustomerAccessAsync(Guid.NewGuid(), Request(Guid.NewGuid()), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GivenBlockCustomerAccess_WhenReasonIsBlank_ThenRejectRequest()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        Authenticate(await RegisterAsync(true, token));

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.BlockCustomerAccessAsync(Guid.NewGuid(), Request(Guid.NewGuid(), "  "), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GivenBlockCustomerAccess_WhenCustomerIsUnknown_ThenReturnNotFound()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        Authenticate(await RegisterAsync(true, token));

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.BlockCustomerAccessAsync(Guid.NewGuid(), Request(Guid.NewGuid()), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GivenBlockCustomerAccess_WhenAlreadyBlocked_ThenRejectDuplicateWithoutNewHistory()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.BlockCustomerAccessAsync(state.Customer.Id, Request(state.Version), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
        (await ApiClient.GetCustomerAccessHistoryAsync(state.Customer.Id, 1, 25, token)).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task GivenRestoreCustomerAccess_WhenVersionIsStale_ThenRejectChange()
    {
        // Arrange
        var token = TestContext.Current.CancellationToken;
        var state = await BlockAsync(token);

        // Act
        var error = await Should.ThrowAsync<Api.ApiException>(() =>
            ApiClient.RestoreCustomerAccessAsync(state.Customer.Id, Request(Guid.NewGuid()), token)
        );

        // Assert
        error.StatusCode.ShouldBe((int)HttpStatusCode.Conflict);
    }

    private static Api.ChangeCustomerAccessRequest Request(Guid? version, string reason = Reason) =>
        new() { Version = version, Reason = reason };

    private async Task<BlockedAccount> BlockAsync(CancellationToken token)
    {
        var customer = await RegisterAsync(false, token);
        var admin = await RegisterAsync(true, token);
        Authenticate(admin);
        var current = (await ApiClient.GetAdminUserByIdAsync(customer.Id, token)).Access.ShouldNotBeNull();
        var result = await ApiClient.BlockCustomerAccessAsync(customer.Id, Request(current.Version), token);
        return new(customer, admin, result.Version.ShouldNotBeNull());
    }

    private Task<Api.CustomerAccessResponse> RestoreAsync(BlockedAccount state, CancellationToken token) =>
        ApiClient.RestoreCustomerAccessAsync(state.Customer.Id, Request(state.Version, "Reviewed"), token);

    private void Authenticate(Account account) =>
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            account.Tokens.AccessToken
        );

    private async Task<Account> RegisterAsync(bool admin, CancellationToken token)
    {
        var email = $"access-{Guid.NewGuid():N}@example.test";

        var user = await ApiClient.RegisterUserAsync(
            new Api.RegisterRequest
            {
                Email = email,
                UserName = email,
                Password = Password,
            },
            token
        );

        var id = user.Id.ShouldNotBeNull();

        if (admin)
        {
            await SetupDbContextAsync(async db =>
            {
                var role = await db.Roles.SingleAsync(role => role.Name == AuthorizationPolicies.AdminRole, token);
                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = id, RoleId = role.Id });
                await db.SaveChangesAsync(token);
            });
        }

        return new(id, email, await LoginAsync(email, token));
    }

    private async Task<BearerTokens> LoginAsync(string email, CancellationToken token)
    {
        // Identity returns the bearer tokens at runtime, but the generated login operation has no response body.
        using var response = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, Password),
            token
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadFromJsonAsync<BearerTokens>(response);
    }

    private sealed record BearerTokens(string AccessToken, string RefreshToken);

    private sealed record Account(Guid Id, string Email, BearerTokens Tokens);

    private sealed record BlockedAccount(Account Customer, Account Admin, Guid Version);
}
