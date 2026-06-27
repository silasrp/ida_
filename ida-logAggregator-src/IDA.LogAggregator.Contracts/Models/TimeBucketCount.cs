namespace IDA.LogAggregator.Contracts.Models;

public sealed record TimeBucketCount(
    DateTimeOffset Timestamp,
    long Total,
    IReadOnlyDictionary<string, long> ByLevel
);

