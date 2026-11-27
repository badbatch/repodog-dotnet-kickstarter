using System.Collections.Immutable;

namespace Simulation;

internal sealed record JourneyRegistration(
    string Name,
    int Count,
    Type? InputType,
    Type? PublishedType,
    Func<IServiceProvider, object?, JourneyContext, List<OperationResult>, CancellationToken, Task<object?>> Execute
);

public sealed class SimulationPlan
{
    public string Name { get; }
    public int Seed { get; }
    public SimulationFailureMode FailureMode { get; }
    internal ImmutableArray<JourneyRegistration> Journeys { get; }

    internal SimulationPlan(
        string name,
        int seed,
        SimulationFailureMode failureMode,
        ImmutableArray<JourneyRegistration> journeys
    )
    {
        Name = name;
        Seed = seed;
        FailureMode = failureMode;
        Journeys = journeys;
    }
}
