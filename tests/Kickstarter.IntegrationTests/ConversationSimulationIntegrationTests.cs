using Kickstarter.Application.Notifications;
using Kickstarter.IntegrationTests.Setup;
using Kickstarter.TestCommon;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Simulation;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class ConversationSimulationIntegrationTests(SqlServerFixture fixture, ITestOutputHelper output)
    : ConversationTestBase(fixture, output)
{
    protected override void SetupTestHostBuilder(IntegrationTestHostBuilder builder)
    {
        base.SetupTestHostBuilder(builder);

        builder.WithConfigureServices(services =>
        {
            services.RemoveAll<INotificationService>();
            services.AddScoped<INotificationService, MockNotificationService>();
        });
    }

    private const string SimulationQuestion = "Can you help with my account?";
    private const string SimulationAnswer = "Please try signing in again.";
    private const string SimulationFollowUp = "I still need help signing in.";

    [Theory]
    [InlineData(Api.ConversationKind.Contact)]
    [InlineData(Api.ConversationKind.BugReport)]
    public async Task GivenConversationSimulation_WhenCustomerFollowsUpAfterResolution_ThenReopenWithHistoryAsync(
        Api.ConversationKind kind
    )
    {
        // Arrange
        var customer = await RegisterAndSignInAsync(false);
        var admin = await RegisterAndSignInAsync(true);

        await using var provider = new ServiceCollection()
            .AddSingleton(new ConversationActors(ApiClient, Authenticate, customer, admin, kind))
            .AddScoped<StartConversationOperation>()
            .AddScoped<ReplyAsSupportOperation>()
            .AddScoped<ResolveConversationOperation>()
            .AddScoped<ReopenConversationOperation>()
            .BuildServiceProvider();

        var plan = new SimulationBuilder($"{kind} conversation lifecycle")
            .Run<ConversationJourney, Unit, Api.ConversationResponse>(1, publish: true)
            .Build();

        // Act
        var result = await new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
            plan,
            TestContext.Current.CancellationToken
        );

        // Assert
        var journey = result.Journeys.ShouldHaveSingleItem();
        journey.Error.ShouldBeNull();
        result.Status.ShouldBe(SimulationStatus.Succeeded);
        var thread = journey.Published.ShouldHaveSingleItem().Value.ShouldBeOfType<Api.ConversationResponse>();
        var summary = thread.Conversation.ShouldNotBeNull();
        summary.Kind.ShouldBe(kind);
        summary.Status.ShouldBe(Api.ConversationStatus.Open);
        var messages = thread.Messages.ShouldNotBeNull().ToArray();
        messages.Select(message => message.Body).ShouldBe([SimulationQuestion, SimulationAnswer, SimulationFollowUp]);
        messages.Select(message => message.FromSupport).ShouldBe([false, true, false]);
        Authenticate(admin);

        var saved = await ApiClient.GetAdminConversationAsync(
            summary.Id.ShouldNotBeNull(),
            TestContext.Current.CancellationToken
        );

        saved.Notifications.ShouldNotBeNull().ShouldHaveSingleItem().Status.ShouldBe("simulated");
        EmailSender.Messages.ShouldBeEmpty();
    }

    private sealed record ConversationActors(
        Api.KickstarterApiClient Client,
        Action<Account> Authenticate,
        Account Customer,
        Account Admin,
        Api.ConversationKind Kind
    );

    private sealed record ConversationVersion(Guid Id, Guid Version);

    private sealed class ConversationJourney : JourneyDefinition<Unit, Api.ConversationResponse>
    {
        public override JourneyPlan<Unit, Api.ConversationResponse> Define() =>
            Journey
                .Start<Unit>()
                .Then<StartConversationOperation, Guid>()
                .Then<ReplyAsSupportOperation, ConversationVersion>()
                .Then<ResolveConversationOperation, ConversationVersion>()
                .Then<ReopenConversationOperation, Api.ConversationResponse>();
    }

    private sealed class StartConversationOperation(ConversationActors actors) : IOperation<Unit, Guid>
    {
        public async Task<Guid> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken)
        {
            actors.Authenticate(actors.Customer);
            var request = CreateRequest(SimulationQuestion);
            request.Email = actors.Customer.Email;

            var receipt = actors.Kind switch
            {
                Api.ConversationKind.Contact => await actors.Client.StartContactConversationAsync(
                    request,
                    cancellationToken
                ),
                Api.ConversationKind.BugReport => await actors.Client.StartBugReportConversationAsync(
                    request,
                    cancellationToken
                ),
                _ => throw new InvalidOperationException($"Unsupported conversation kind: {actors.Kind}"),
            };

            return receipt.Id.ShouldNotBeNull();
        }
    }

    private sealed class ReplyAsSupportOperation(ConversationActors actors) : IOperation<Guid, ConversationVersion>
    {
        public async Task<ConversationVersion> ExecuteAsync(
            Guid input,
            JourneyContext context,
            CancellationToken cancellationToken
        )
        {
            actors.Authenticate(actors.Admin);
            var thread = await actors.Client.GetAdminConversationAsync(input, cancellationToken);

            var reply = await actors.Client.SendAdminConversationMessageAsync(
                input,
                new Api.SendConversationMessageRequest { Body = SimulationAnswer, Version = thread.Version },
                cancellationToken
            );

            reply.NotificationQueued.ShouldBe(false);
            return new(input, reply.Version.ShouldNotBeNull());
        }
    }

    private sealed class ResolveConversationOperation(ConversationActors actors)
        : IOperation<ConversationVersion, ConversationVersion>
    {
        public async Task<ConversationVersion> ExecuteAsync(
            ConversationVersion input,
            JourneyContext context,
            CancellationToken cancellationToken
        )
        {
            actors.Authenticate(actors.Admin);

            var resolved = await actors.Client.ResolveAdminConversationAsync(
                input.Id,
                new Api.ResolveRequest { Version = input.Version },
                cancellationToken
            );

            var thread = await actors.Client.GetAdminConversationAsync(input.Id, cancellationToken);
            thread.Conversation.ShouldNotBeNull().Status.ShouldBe(Api.ConversationStatus.Resolved);
            return new(input.Id, resolved.Version.ShouldNotBeNull());
        }
    }

    private sealed class ReopenConversationOperation(ConversationActors actors)
        : IOperation<ConversationVersion, Api.ConversationResponse>
    {
        public async Task<Api.ConversationResponse> ExecuteAsync(
            ConversationVersion input,
            JourneyContext context,
            CancellationToken cancellationToken
        )
        {
            actors.Authenticate(actors.Customer);

            await actors.Client.SendMyConversationMessageAsync(
                input.Id,
                new Api.SendConversationMessageRequest { Body = SimulationFollowUp, Version = input.Version },
                cancellationToken
            );

            return await actors.Client.GetMyConversationAsync(input.Id, cancellationToken);
        }
    }
}
