namespace IDA.LogAggregator.Contracts.Models;

public sealed record LogSearchRequest(
    string? Query,
    string? Level,
    string? Host,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Size = 200
);

