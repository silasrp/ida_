namespace IDA.LogAggregator.Contracts.Models;

public sealed record LogEventDto(
    DateTimeOffset Timestamp,
    string Level,
    string Message,
    string Host,
    string Source,
    string? CorrelationId,
    IReadOnlyDictionary<string, object?> Fields
);

