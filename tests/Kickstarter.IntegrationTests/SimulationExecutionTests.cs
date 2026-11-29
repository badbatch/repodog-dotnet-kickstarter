using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Simulation;
using Xunit;

namespace Kickstarter.IntegrationTests;

public sealed class SimulationExecutionTests
{
    private static readonly int[] ExpectedPublishedAttemptIndexes = [1, 2, 1];

    [Theory]
    [InlineData(SimulationFailureMode.FailFast, 1)]
    [InlineData(SimulationFailureMode.Continue, 3)]
    public async Task GivenExecuteAsync_WhenAnOperationFails_ThenFailureModeControlsRemainingExecutions(
        SimulationFailureMode mode,
        int expected
    )
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<FailOperation>();
        await using var provider = services.BuildServiceProvider();

        var plan = new SimulationBuilder("Failure")
            .WithFailureMode(mode)
            .Run<FailJourney, Unit, int>(3, publish: true)
            .Build();

        // Act
        var result = await new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
            plan,
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Failed.ShouldBe(expected);
        result.Status.ShouldBe(SimulationStatus.Failed);
        result.Journeys.ShouldAllBe(journey => journey.Published.Count == 0 && journey.Operations.Count == 1);
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenBatchesAndRunsRepeat_ThenAttemptIndexesRestartForEachBatch()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<RepeatOperation>();
        await using var provider = services.BuildServiceProvider();

        var plan = new SimulationBuilder("Repeated batches")
            .WithFailureMode(SimulationFailureMode.Continue)
            .Run<RepeatJourney, Unit, int>(3, publish: true)
            .Run<RepeatJourney, Unit, int>(2, publish: true)
            .Build();

        var executor = new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>());

        // Act
        var result = await executor.ExecuteAsync(plan, TestContext.Current.CancellationToken);
        var repeated = await executor.ExecuteAsync(plan, TestContext.Current.CancellationToken);

        // Assert
        foreach (var run in new[] { result, repeated })
        {
            run.Failed.ShouldBe(2);
            run.Journeys.SelectMany(journey => journey.Published)
                .Select(value => (int)value.Value)
                .ShouldBe(ExpectedPublishedAttemptIndexes);
        }
    }

    [Fact]
    public void GivenSimulationTimeProvider_WhenTimeAdvances_ThenReturnTheNewTimeInUtc()
    {
        // Arrange
        var start = new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.FromHours(1));
        var clock = new SimulationTimeProvider(start);

        // Act
        clock.Advance(TimeSpan.FromHours(2));

        // Assert
        clock.GetUtcNow().ShouldBe(new DateTimeOffset(2026, 7, 1, 11, 0, 0, TimeSpan.Zero));
        clock.GetUtcNow().Offset.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenResultsArePublished_ThenDependentJourneysReceiveTypedInputs()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<GenerateOperation>();
        services.AddScoped<ConsumeOperation>();
        await using var provider = services.BuildServiceProvider();

        var plan = new SimulationBuilder("Success")
            .WithSeed(42)
            .Run<GenerateJourney, Unit, int>(3, publish: true)
            .Run<ConsumeJourney, int, string>(4, publish: true)
            .Build();

        var executor = new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>());

        // Act
        var result = await executor.ExecuteAsync(plan, TestContext.Current.CancellationToken);
        var repeated = await executor.ExecuteAsync(plan, TestContext.Current.CancellationToken);

        // Assert
        result.Succeeded.ShouldBe(7);
        result.Failed.ShouldBe(0);

        result
            .Journeys.SelectMany(journey => journey.Published)
            .Select(value => value.Value)
            .ShouldBe(repeated.Journeys.SelectMany(journey => journey.Published).Select(value => value.Value));

        var inputs = result
            .Journeys.Take(3)
            .SelectMany(journey => journey.Published)
            .Select(value => value.Value.ToString())
            .ToArray();

        result.Journeys.Skip(3).ShouldAllBe(journey => inputs.Contains((string)journey.Published.Single().Value));
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenAllProducersFail_ThenDependentInstancesAreSkippedAfterOneDependencyFailure()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<FailOperation>();
        await using var provider = services.BuildServiceProvider();

        var plan = new SimulationBuilder("Missing input")
            .WithFailureMode(SimulationFailureMode.Continue)
            .Run<FailJourney, Unit, int>(2, publish: true)
            .Run<ConsumeJourney, int, string>(10)
            .Build();

        // Act
        var result = await new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
            plan,
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Failed.ShouldBe(3);
        result.Journeys[^1].Error.ShouldNotBeNull().ShouldContain("No successful journey published Int32");
        result.Journeys[^1].Operations.ShouldBeEmpty();
    }

    [Fact]
    public void GivenBuild_WhenInputHasNoPrecedingPublisher_ThenPlanIsRejected()
    {
        // Arrange
        var builder = new SimulationBuilder("Invalid").Run<ConsumeJourney, int, string>(1);

        // Act / Assert
        Should.Throw<InvalidOperationException>(() => builder.Build());
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenCancellationIsRequested_ThenCancellationPropagates()
    {
        // Arrange
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var plan = new SimulationBuilder("Cancelled").Run<GenerateJourney, Unit, int>(1).Build();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        // Act / Assert
        await Should.ThrowAsync<OperationCanceledException>(() =>
            new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
                plan,
                cancellation.Token
            )
        );
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenALaterStepFails_ThenEarlierOutcomesAreReportedWithoutPublication()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddScoped<GenerateOperation>();
        services.AddScoped<FailAfterGenerateOperation>();
        await using var provider = services.BuildServiceProvider();

        var plan = new SimulationBuilder("Partial failure")
            .Run<PartialFailureJourney, Unit, int>(1, publish: true)
            .Build();

        // Act
        var result = await new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
            plan,
            TestContext.Current.CancellationToken
        );

        // Assert
        var journey = result.Journeys.Single();
        journey.Published.ShouldBeEmpty();
        journey.Operations.Count.ShouldBe(2);
        journey.Operations[0].Error.ShouldBeNull();
        journey.Operations[1].Error.ShouldNotBeNull();
    }

    [Fact]
    public async Task GivenExecuteAsync_WhenJourneysRepeat_ThenEachScopeIsDisposedBeforePublication()
    {
        // Arrange
        var probe = new DisposalProbe();
        var services = new ServiceCollection();
        services.AddSingleton(probe);
        services.AddScoped<ScopedOperation>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var plan = new SimulationBuilder("Scopes").Run<ScopedJourney, Unit, int>(3, publish: true).Build();

        // Act
        var result = await new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>()).ExecuteAsync(
            plan,
            TestContext.Current.CancellationToken
        );

        // Assert
        result.Succeeded.ShouldBe(3);
        probe.Created.ShouldBe(3);
        probe.Disposed.ShouldBe(3);

        result
            .Journeys.SelectMany(journey => journey.Published)
            .Select(value => value.Value)
            .ShouldBe(new object[] { 1, 2, 3 });
    }

    public sealed class DisposalProbe
    {
        public int Created { get; set; }
        public int Disposed { get; set; }
    }

    public sealed class ScopedOperation(DisposalProbe probe) : IOperation<Unit, int>, IAsyncDisposable
    {
        private readonly int number = ++probe.Created;

        public Task<int> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken)
        {
            probe.Disposed.ShouldBe(number - 1);
            return Task.FromResult(number);
        }

        public ValueTask DisposeAsync()
        {
            probe.Disposed++;
            return ValueTask.CompletedTask;
        }
    }

    public sealed class ScopedJourney : JourneyDefinition<Unit, int>
    {
        public override JourneyPlan<Unit, int> Define() => Journey.Start<Unit>().Then<ScopedOperation, int>();
    }

    public sealed class FailAfterGenerateOperation : IOperation<int, int>
    {
        public Task<int> ExecuteAsync(int input, JourneyContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Later step failed");
    }

    public sealed class PartialFailureJourney : JourneyDefinition<Unit, int>
    {
        public override JourneyPlan<Unit, int> Define() =>
            Journey.Start<Unit>().Then<GenerateOperation, int>().Then<FailAfterGenerateOperation, int>();
    }

    public sealed class GenerateOperation : IOperation<Unit, int>
    {
        public Task<int> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken) =>
            Task.FromResult(context.Random.Next());
    }

    public sealed class ConsumeOperation : IOperation<int, string>
    {
        public Task<string> ExecuteAsync(int input, JourneyContext context, CancellationToken cancellationToken) =>
            Task.FromResult(input.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public sealed class FailOperation : IOperation<Unit, int>
    {
        public Task<int> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Expected failure");
    }

    public sealed class GenerateJourney : JourneyDefinition<Unit, int>
    {
        public override JourneyPlan<Unit, int> Define() => Journey.Start<Unit>().Then<GenerateOperation, int>();
    }

    public sealed class ConsumeJourney : JourneyDefinition<int, string>
    {
        public override JourneyPlan<int, string> Define() => Journey.Start<int>().Then<ConsumeOperation, string>();
    }

    public sealed class FailJourney : JourneyDefinition<Unit, int>
    {
        public override JourneyPlan<Unit, int> Define() => Journey.Start<Unit>().Then<FailOperation, int>();
    }

    private sealed class RepeatJourney : JourneyDefinition<Unit, int>
    {
        public override JourneyPlan<Unit, int> Define() => Journey.Start<Unit>().Then<RepeatOperation, int>();
    }

    private sealed class RepeatOperation : IOperation<Unit, int>
    {
        public Task<int> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken) =>
            context.RepetitionIndex == 0
                ? throw new InvalidOperationException("The first attempt fails.")
                : Task.FromResult(context.RepetitionIndex);
    }
}
