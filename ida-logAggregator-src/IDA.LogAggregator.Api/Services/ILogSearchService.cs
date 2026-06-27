using IDA.LogAggregator.Contracts.Models;

namespace IDA.LogAggregator.Api.Services;

public interface ILogSearchService
{
    Task<LogSearchResponse> SearchAsync(LogSearchRequest request, CancellationToken ct);
    Task<IReadOnlyList<TimeBucketCount>> AggregateCountsAsync(DateTimeOffset? from, DateTimeOffset? to, string interval, CancellationToken ct);
}

