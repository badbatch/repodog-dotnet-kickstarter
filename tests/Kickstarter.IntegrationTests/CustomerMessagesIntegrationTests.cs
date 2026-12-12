using System.Net;
using System.Net.Http.Headers;
using Kickstarter.Api.Authorization;
using Kickstarter.Application.Contracts.Messages;
using Kickstarter.Application.Contracts.Users;
using Kickstarter.Domain.Enums;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class CustomerMessagesIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : BaseTest(fixture, output)
{
    [Theory]
    [InlineData("contact", CustomerMessageKind.Contact, false)]
    [InlineData("bug-reports", CustomerMessageKind.BugReport, true)]
    public async Task GivenCustomerMessage_WhenSubmitted_ThenListItForAdmins(
        string endpoint,
        CustomerMessageKind kind,
        bool includeMetadata
    )
    {
        // Arrange
        var metadata = includeMetadata ? new CustomerMessageMetadata("frontend-request-42", "bff-correlation-7") : null;

        var request = new SubmitCustomerMessageRequest(
            "customer@example.test",
            " Need help ",
            " I have a question. ",
            metadata
        );

        var cancellationToken = TestContext.Current.CancellationToken;
        var customer = await SignInAsync(false);
        var admin = await SignInAsync(true);
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customer.AccessToken);

        // Act
        using var submitted = await TestClient.PostAsJsonWithDefaultsAsync(
            $"/api/v1/messages/{endpoint}",
            request,
            cancellationToken
        );

        var receipt = await ReadFromJsonAsync<CustomerMessageReceipt>(submitted);
        using var forbidden = await TestClient.GetAsync("/api/v1/admin/messages", cancellationToken);
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        using var listed = await TestClient.GetAsync("/api/v1/admin/messages?pageSize=1", cancellationToken);
        var page = await ReadFromJsonAsync<CustomerMessagePage>(listed);

        // Assert
        submitted.StatusCode.ShouldBe(HttpStatusCode.Created);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var message = page.Items.ShouldHaveSingleItem();
        message.Id.ShouldBe(receipt.Id);
        message.CustomerId.ShouldNotBeNull();
        message.Kind.ShouldBe(kind);
        message.Email.ShouldBe(request.Email);
        message.Subject.ShouldBe(request.Subject.Trim());
        message.Body.ShouldBe(request.Body.Trim());
        message.Metadata.ShouldBe(metadata);
    }

    [Fact]
    public async Task GivenAnonymousCaller_WhenUsingMessagingEndpoints_ThenReturnUnauthorized()
    {
        // Arrange
        var request = new SubmitCustomerMessageRequest("customer@example.test", "Need help", "I have a question.");
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        using var submitted = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/messages/contact",
            request,
            cancellationToken
        );

        using var listed = await TestClient.GetAsync("/api/v1/admin/messages", cancellationToken);

        // Assert
        submitted.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        listed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GivenBlankMessage_WhenSubmitted_ThenReturnBadRequest()
    {
        // Arrange
        var customer = await SignInAsync(false);
        TestClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customer.AccessToken);
        var request = new SubmitCustomerMessageRequest("customer@example.test", "Need help", " ");

        // Act
        using var response = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/messages/contact",
            request,
            TestContext.Current.CancellationToken
        );

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<BearerTokens> SignInAsync(bool privileged)
    {
        var email = $"messages-{Guid.NewGuid():N}@example.test";
        const string password = "P@ssword12345";

        using var registration = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, password, email),
            TestContext.Current.CancellationToken
        );

        registration.StatusCode.ShouldBe(HttpStatusCode.Created);

        if (privileged)
        {
            await SetupDbContextAsync(async db =>
            {
                var user = await db.Users.SingleAsync(
                    user => user.Email == email,
                    TestContext.Current.CancellationToken
                );

                var role = await db.Roles.SingleAsync(
                    role => role.Name == AuthorizationPolicies.CustomerMessageAdminRole,
                    TestContext.Current.CancellationToken
                );

                db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            });
        }

        using var login = await TestClient.PostAsJsonWithDefaultsAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, password),
            TestContext.Current.CancellationToken
        );

        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await ReadFromJsonAsync<BearerTokens>(login);
    }

    private sealed record BearerTokens(string AccessToken, string RefreshToken);
}
