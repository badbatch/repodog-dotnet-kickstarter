using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;

namespace Simulation;

public sealed class SimulationExecutor(IServiceScopeFactory scopeFactory)
{
    public async Task<SimulationResult> ExecuteAsync(SimulationPlan plan, CancellationToken cancellationToken = default)
    {
        var executionId = Guid.NewGuid();
        var random = new Random(plan.Seed);
        var published = new Dictionary<Type, List<object>>();
        var results = new List<JourneyExecutionResult>();

        foreach (var journey in plan.Journeys)
        {
            for (var i = 0; i < journey.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var started = DateTimeOffset.UtcNow;
                var context = new JourneyContext(Guid.NewGuid(), new Random(random.Next())) { RepetitionIndex = i };
                var operations = new List<OperationResult>();
                var outcomes = new List<PublishedResult>();
                string? error = null;
                var missingDependency = false;

                try
                {
                    object? input = null;

                    if (journey.InputType is { } inputType)
                    {
                        if (!published.TryGetValue(inputType, out var candidates) || candidates.Count == 0)
                        {
                            missingDependency = true;

                            throw new InvalidOperationException(
                                $"No successful journey published {inputType.Name}; skipping remaining instances."
                            );
                        }

                        input = candidates[context.Random.Next(candidates.Count)];
                    }

                    object? output;

                    await using (var scope = scopeFactory.CreateAsyncScope())
                    {
                        output = await journey.Execute(
                            scope.ServiceProvider,
                            input,
                            context,
                            operations,
                            cancellationToken
                        );
                    }

                    if (journey.PublishedType is { } outputType && output is not null)
                    {
                        if (!published.TryGetValue(outputType, out var values))
                        {
                            values = [];
                            published.Add(outputType, values);
                        }

                        values.Add(output);
                        outcomes.Add(new(outputType.Name, output));
                    }
                }
                catch (Exception exception)
                    when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    error = exception.ToString();
                }

                results.Add(
                    new(
                        context.ExecutionId,
                        journey.Name,
                        started,
                        DateTimeOffset.UtcNow,
                        operations.ToImmutableArray(),
                        outcomes.ToImmutableArray(),
                        error
                    )
                );

                if (error is not null && plan.FailureMode == SimulationFailureMode.FailFast)
                {
                    return GetResult();
                }

                if (missingDependency)
                {
                    break;
                }
            }
        }

        return GetResult();

        SimulationResult GetResult()
        {
            var failed = results.Count(result => result.Error is not null);

            return new(
                executionId,
                failed == 0 ? SimulationStatus.Succeeded : SimulationStatus.Failed,
                results.Count - failed,
                failed,
                results.ToImmutableArray()
            );
        }
    }
}
