using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Simulation.UnitTests;

public sealed class SimulationExecutorTests
{
    [Fact]
    public async Task GivenExecuteAsync_WhenCancellationIsRequested_ThenCancellationPropagates()
    {
        // Arrange
        var plan = new SimulationBuilder("Cancelled").Run<EmptyJourney, Unit, Unit>(1).Build();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        // Act / Assert
        await Should.ThrowAsync<OperationCanceledException>(() =>
            new SimulationExecutor(new UnusedScopeFactory()).ExecuteAsync(plan, cancellation.Token)
        );
    }

    private sealed class UnusedScopeFactory : IServiceScopeFactory
    {
        public IServiceScope CreateScope() =>
            throw new InvalidOperationException("A cancelled run must stop before creating a scope.");
    }

    private sealed class EmptyJourney : JourneyDefinition<Unit, Unit>
    {
        public override JourneyPlan<Unit, Unit> Define() => Journey.Start<Unit>();
    }
}
