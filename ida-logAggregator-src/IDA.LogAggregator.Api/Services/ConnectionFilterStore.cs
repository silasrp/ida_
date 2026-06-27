using System.Collections.Concurrent;

namespace IDA.LogAggregator.Api.Services;

public sealed class ConnectionFilterStore
{
    private readonly ConcurrentDictionary<string, StreamFilter> _filters = new();
    public void Set(string connectionId, StreamFilter filter) => _filters[connectionId] = filter;
    public void Remove(string connectionId) => _filters.TryRemove(connectionId, out _);
    public IEnumerable<KeyValuePair<string, StreamFilter>> All() => _filters;
}

