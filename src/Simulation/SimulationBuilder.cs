using System.Collections.Immutable;

namespace Simulation;

public sealed class SimulationBuilder(string name)
{
    private readonly List<JourneyRegistration> journeys = [];
    private int seed;
    private SimulationFailureMode failureMode;

    public SimulationBuilder WithSeed(int value)
    {
        seed = value;
        return this;
    }

    public SimulationBuilder WithFailureMode(SimulationFailureMode value)
    {
        failureMode = value;
        return this;
    }

    public SimulationBuilder Run<TJourney, TInput, TOutput>(int count, bool publish = false)
        where TJourney : JourneyDefinition<TInput, TOutput>, new()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var plan = new TJourney().Define();

        journeys.Add(
            new(
                typeof(TJourney).Name,
                count,
                typeof(TInput) == typeof(Unit) ? null : typeof(TInput),
                publish ? typeof(TOutput) : null,
                async (services, input, context, results, ct) =>
                    await plan.Execute(
                        input is TInput typed ? typed
                            : typeof(TInput) == typeof(Unit) ? (TInput)(object)new Unit()
                            : throw new InvalidOperationException($"Missing input {typeof(TInput).Name}."),
                        services,
                        context,
                        results,
                        ct
                    )
            )
        );

        return this;
    }

    public SimulationPlan Build()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var available = new HashSet<Type>();

        foreach (var journey in journeys)
        {
            if (journey.InputType is { } input && !available.Contains(input))
            {
                throw new InvalidOperationException($"No preceding journey publishes {input.Name} for {journey.Name}.");
            }

            if (journey.PublishedType is { } output)
            {
                available.Add(output);
            }
        }

        return new(name, seed, failureMode, journeys.ToImmutableArray());
    }
}
