namespace IDA.LogAggregator.Contracts.Models;

public sealed record LogSearchResponse(
    long Total,
    IReadOnlyList<LogEventDto> Items
);

