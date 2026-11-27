namespace Simulation;

public enum SimulationFailureMode
{
    FailFast,
    Continue,
}

public enum SimulationStatus
{
    Succeeded,
    Failed,
}

public sealed record OperationResult(string Name, DateTimeOffset StartedAt, DateTimeOffset EndedAt, string? Error);

public sealed record PublishedResult(string Type, object Value);

public sealed record JourneyExecutionResult(
    Guid ExecutionId,
    string Name,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    IReadOnlyList<OperationResult> Operations,
    IReadOnlyList<PublishedResult> Published,
    string? Error
);

public sealed record SimulationResult(
    Guid ExecutionId,
    SimulationStatus Status,
    int Succeeded,
    int Failed,
    IReadOnlyList<JourneyExecutionResult> Journeys
);
