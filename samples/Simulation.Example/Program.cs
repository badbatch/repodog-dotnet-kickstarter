using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Simulation;

namespace SimulationExample;

internal static class Program
{
    private static async Task<int> Main()
    {
        await using var provider = new ServiceCollection().AddScoped<GenerateReadingOperation>().BuildServiceProvider();

        var plan = new SimulationBuilder("Generate sample readings")
            .WithSeed(42)
            .Run<GenerateReadingJourney, Unit, SampleReading>(3, publish: true)
            .Build();

        var executor = new SimulationExecutor(provider.GetRequiredService<IServiceScopeFactory>());
        var result = await executor.ExecuteAsync(plan);
        var readings = result.Journeys.SelectMany(journey => journey.Published).Select(output => output.Value);
        Console.WriteLine(JsonSerializer.Serialize(readings));

        return result.Status == SimulationStatus.Succeeded ? 0 : 1;
    }
}

internal sealed record SampleReading(int Number, int Value);

internal sealed class GenerateReadingJourney : JourneyDefinition<Unit, SampleReading>
{
    public override JourneyPlan<Unit, SampleReading> Define() =>
        Journey.Start<Unit>().Then<GenerateReadingOperation, SampleReading>();
}

internal sealed class GenerateReadingOperation : IOperation<Unit, SampleReading>
{
    public Task<SampleReading> ExecuteAsync(Unit input, JourneyContext context, CancellationToken cancellationToken) =>
        Task.FromResult(new SampleReading(context.RepetitionIndex + 1, context.Random.Next(100)));
}
