using System.Collections.Concurrent;
using IDA.LogAggregator.Contracts.Models;

namespace IDA.LogAggregator.Api.Services;

public sealed class LiveRingBuffer
{
    private readonly int _capacity;
    private readonly ConcurrentQueue<LogEventDto> _queue = new();

    public LiveRingBuffer(IConfiguration cfg)
        => _capacity = int.TryParse(cfg["LiveStream:RingBufferSize"], out var n) ? Math.Max(10, n) : 500;

    public void Add(LogEventDto item)
    {
        _queue.Enqueue(item);
        while (_queue.Count > _capacity && _queue.TryDequeue(out _)) { }
    }

    public IReadOnlyList<LogEventDto> GetRecent(int count)
    {
        var arr = _queue.ToArray();
        if (arr.Length <= count) return arr;
        return arr[^count..];
    }
}

