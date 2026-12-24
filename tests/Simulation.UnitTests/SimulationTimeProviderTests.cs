using Shouldly;
using Xunit;

namespace Simulation.UnitTests;

public sealed class SimulationTimeProviderTests
{
    [Fact]
    public void GivenAdvance_WhenTimeAdvances_ThenReturnTheNewTimeInUtc()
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
}
