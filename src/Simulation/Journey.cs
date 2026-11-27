using Microsoft.Extensions.DependencyInjection;

namespace Simulation;

public readonly record struct Unit;

public interface IOperation<in TInput, TOutput>
{
    Task<TOutput> ExecuteAsync(TInput input, JourneyContext context, CancellationToken cancellationToken);
}

public sealed record JourneyContext(Guid ExecutionId, Random Random)
{
    /// <summary>The zero-based attempt index within this journey registration.</summary>
    public int RepetitionIndex { get; init; }
}

public abstract class JourneyDefinition<TInput, TOutput>
{
    public abstract JourneyPlan<TInput, TOutput> Define();
}

public sealed class JourneyPlan<TInput, TOutput>
{
    internal Func<
        TInput,
        IServiceProvider,
        JourneyContext,
        List<OperationResult>,
        CancellationToken,
        Task<TOutput>
    > Execute { get; }

    internal JourneyPlan(
        Func<TInput, IServiceProvider, JourneyContext, List<OperationResult>, CancellationToken, Task<TOutput>> execute
    )
    {
        Execute = execute;
    }

    public JourneyPlan<TInput, TNext> Then<TOperation, TNext>()
        where TOperation : IOperation<TOutput, TNext>
    {
        return new(
            async (input, services, context, results, ct) =>
            {
                var previous = await Execute(input, services, context, results, ct);
                ct.ThrowIfCancellationRequested();
                var started = DateTimeOffset.UtcNow;

                try
                {
                    var output = await services.GetRequiredService<TOperation>().ExecuteAsync(previous, context, ct);
                    results.Add(new(typeof(TOperation).Name, started, DateTimeOffset.UtcNow, null));
                    return output;
                }
                catch (Exception exception)
                    when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    results.Add(new(typeof(TOperation).Name, started, DateTimeOffset.UtcNow, exception.ToString()));
                    throw;
                }
            }
        );
    }
}

public static class Journey
{
    public static JourneyPlan<TInput, TInput> Start<TInput>() => new((input, _, _, _, _) => Task.FromResult(input));
}
