using Microsoft.AspNetCore.SignalR;
using IDA.LogAggregator.Api.Services;
using IDA.LogAggregator.Contracts.Models;

namespace IDA.LogAggregator.Api.Hubs;

public sealed class LogStreamHub : Hub
{
    private readonly ConnectionFilterStore _filters;
    private readonly LiveRingBuffer _buffer;

    public LogStreamHub(ConnectionFilterStore filters, LiveRingBuffer buffer)
    {
        _filters = filters;
        _buffer = buffer;
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _filters.Remove(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    public Task SetFilters(string? level, string? host, string? contains)
    {
        _filters.Set(Context.ConnectionId, new StreamFilter(level, host, contains));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LogEventDto>> GetRecent(int count = 200)
        => Task.FromResult(_buffer.GetRecent(Math.Clamp(count, 1, 2000)));
}

