using Shouldly;
using Xunit;

namespace Simulation.UnitTests;

public sealed class SimulationBuilderTests
{
    [Fact]
    public void GivenBuild_WhenInputHasNoPrecedingPublisher_ThenPlanIsRejected()
    {
        // Arrange
        var builder = new SimulationBuilder("Invalid").Run<ConsumeJourney, int, int>(1);

        // Act / Assert
        Should.Throw<InvalidOperationException>(() => builder.Build());
    }

    private sealed class ConsumeJourney : JourneyDefinition<int, int>
    {
        public override JourneyPlan<int, int> Define() => Journey.Start<int>();
    }
}
