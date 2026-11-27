namespace Simulation;

public sealed class SimulationTimeProvider(DateTimeOffset? startsAtUtc = null) : TimeProvider
{
    private DateTimeOffset utcNow = startsAtUtc?.ToUniversalTime() ?? DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public void Advance(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(duration),
                "The simulation clock must advance by a positive duration."
            );
        }

        utcNow = utcNow.Add(duration);
    }
}
