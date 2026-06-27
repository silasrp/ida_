using System.Text.Json;
using Confluent.Kafka;
using Microsoft.AspNetCore.SignalR;
using IDA.LogAggregator.Api.Hubs;
using IDA.LogAggregator.Contracts.Models;

namespace IDA.LogAggregator.Api.Services;

public sealed class KafkaLiveConsumerService : BackgroundService
{
    private readonly ILogger<KafkaLiveConsumerService> _logger;
    private readonly IConfiguration _cfg;
    private readonly IHubContext<LogStreamHub> _hub;
    private readonly ConnectionFilterStore _filters;
    private readonly LiveRingBuffer _buffer;

    public KafkaLiveConsumerService(ILogger<KafkaLiveConsumerService> logger, IConfiguration cfg, IHubContext<LogStreamHub> hub, ConnectionFilterStore filters, LiveRingBuffer buffer)
    {
        _logger = logger;
        _cfg = cfg;
        _hub = hub;
        _filters = filters;
        _buffer = buffer;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var conf = new ConsumerConfig
        {
            BootstrapServers = _cfg["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = _cfg["Kafka:GroupId"] ?? "IDA-api",
            AutoOffsetReset = AutoOffsetReset.Latest,
            EnableAutoCommit = true
        };

        var topic = _cfg["Kafka:TopicProcessed"] ?? "IDA-processed-logs";

        using var consumer = new ConsumerBuilder<Ignore, string>(conf)
            .SetErrorHandler((_, e) => _logger.LogWarning("Kafka error: {Reason}", e.Reason))
            .Build();

        consumer.Subscribe(topic);
        _logger.LogInformation("Kafka live consumer started. Topic={Topic}", topic);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var cr = consumer.Consume(stoppingToken);
                if (cr?.Message?.Value is null) continue;
                var dto = Parse(cr.Message.Value);
                if (dto is null) continue;

                _buffer.Add(dto);
                await BroadcastFiltered(dto, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Kafka loop error");
                await Task.Delay(1000, stoppingToken);
            }
        }

        try { consumer.Close(); } catch { }
    }

    private async Task BroadcastFiltered(LogEventDto dto, CancellationToken ct)
    {
        var tasks = new List<Task>();
        foreach (var kv in _filters.All())
            if (kv.Value.Matches(dto.Level, dto.Host, dto.Message))
                tasks.Add(_hub.Clients.Client(kv.Key).SendAsync("logEvent", dto, ct));

        if (tasks.Count == 0)
            tasks.Add(_hub.Clients.All.SendAsync("logEvent", dto, ct));

        await Task.WhenAll(tasks);
    }

    private static LogEventDto? Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;

            string GetStr(params string[] p)
            {
                foreach (var path in p)
                    if (TryGet(r, path, out var v) && v.ValueKind == JsonValueKind.String)
                        return v.GetString() ?? "";
                return "";
            }

            DateTimeOffset ts = DateTimeOffset.UtcNow;
            if (TryGet(r, "@timestamp", out var t) && t.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(t.GetString(), out var parsed))
                ts = parsed;

            var level = GetStr("log.level", "level");
            if (string.IsNullOrWhiteSpace(level)) level = "INFO";
            var msg = GetStr("message");
            var host = GetStr("host.name", "host");
            if (string.IsNullOrWhiteSpace(host)) host = "unknown";
            var source = GetStr("event.dataset", "log.file.path", "source");
            if (string.IsNullOrWhiteSpace(source)) source = "app";
            var corr = GetStr("correlation.id", "CorrelationId");
            if (string.IsNullOrWhiteSpace(corr)) corr = null;

            return new LogEventDto(ts, level, msg, host, source, corr, JsonToDict(r));
        }
        catch { return null; }
    }

    private static bool TryGet(JsonElement e, string dotted, out JsonElement value)
    {
        value = e;
        foreach (var part in dotted.Split('.'))
            if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(part, out var tmp)) value = tmp;
            else return false;
        return true;
    }

    private static Dictionary<string, object?> JsonToDict(JsonElement e)
    {
        object? C(JsonElement el) => el.ValueKind switch
        {
            JsonValueKind.Object => el.EnumerateObject().ToDictionary(p => p.Name, p => C(p.Value)),
            JsonValueKind.Array => el.EnumerateArray().Select(C).ToList(),
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
        return (Dictionary<string, object?>)C(e)!;
    }
}

