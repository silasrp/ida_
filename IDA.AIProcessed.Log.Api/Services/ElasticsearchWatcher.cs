using IDA.AIProcessed.Log.Api.Hubs;
using IDA.AIProcessed.Log.Api.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace IDA.AIProcessed.Log.Api.Services
{
    public class ElasticsearchWatcher : BackgroundService
    {
        private readonly HttpClient _http;
        private readonly IHubContext<LogsHub> _hub;
        private readonly ILogger<ElasticsearchWatcher> _logger;
        // ✅ Always track UTC
        private DateTime _lastSeenUtc = DateTime.UtcNow.AddSeconds(-30);

        // ensure we don't send documents indexed before the watcher started
        private readonly DateTime _startedUtc;

        // ✅ Time‑bounded de‑duplication (NO memory leak)
        private readonly ConcurrentDictionary<string, DateTime> _sentIds =
            new ConcurrentDictionary<string, DateTime>();

        private static readonly TimeSpan SENT_ID_TTL = TimeSpan.FromMinutes(5);

        private const int PAGE_SIZE = 50;
        private static readonly TimeSpan POLL_DELAY = TimeSpan.FromSeconds(2);

        public ElasticsearchWatcher(
            IHttpClientFactory factory,
            IHubContext<LogsHub> hub, ILogger<ElasticsearchWatcher> logger)
        {
            _http = factory.CreateClient("elasticsearch");
            _hub = hub;
            _logger = logger;

            // record when the service started so we don't retroactively send old logs
            _startedUtc = DateTime.UtcNow;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    EvictOldIds();

                    // never query for records older than when this watcher started
                    var effectiveSince = _lastSeenUtc < _startedUtc ? _startedUtc : _lastSeenUtc;

                    _logger.LogInformation("Watcher tick: sinceUtc={sinceUtc:o}", effectiveSince);
                    var body = BuildQuery(effectiveSince);

                    using var content = new StringContent(
                        JsonSerializer.Serialize(body),
                        Encoding.UTF8,
                        "application/json");

                    var response = await _http.PostAsync(
                        "ai-processed-logs/_search",
                        content,
                        stoppingToken);

                    if (!response.IsSuccessStatusCode)
                    {
                        await Task.Delay(POLL_DELAY, stoppingToken);
                        continue;
                    }

                    using var stream = await response.Content.ReadAsStreamAsync(stoppingToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: stoppingToken);

                    var hits = doc.RootElement
                        .GetProperty("hits")
                        .GetProperty("hits");

                    if (hits.GetArrayLength() == 0)
                    {
                        await Task.Delay(POLL_DELAY, stoppingToken);
                        continue;
                    }

                    DateTime maxSeenUtc = _lastSeenUtc;

                    foreach (var hit in hits.EnumerateArray())
                    {
                        var id = hit.GetProperty("_id").GetString();
                        if (string.IsNullOrWhiteSpace(id))
                            continue;

                        // ✅ HARD de‑dup but time‑bounded
                        if (_sentIds.ContainsKey(id))
                            continue;

                        var sourceJson = hit.GetProperty("_source").GetRawText();
                        var log = JsonSerializer.Deserialize<AiProcessedLog>(
                            sourceJson,
                            new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });

                        if (log == null)
                            continue;

                        log.id = id;

                        // Ensure we compare UTC times
                        var utcTime = log.log_datetime.Kind == DateTimeKind.Utc
                            ? log.log_datetime
                            : log.log_datetime.ToUniversalTime();

                        AttachGptEnrichment(log);

                        // ✅ KEEP EXISTING UI CONTRACT
                        await _hub.Clients
                            .Group("dashboard")
                            .SendAsync("NewLog", log, stoppingToken);

                        _sentIds[id] = DateTime.UtcNow;

                        if (utcTime > maxSeenUtc)
                            maxSeenUtc = utcTime;
                    }

                    // ✅ SAFETY: always advance even if timestamps collide
                    if (maxSeenUtc <= _lastSeenUtc)
                        maxSeenUtc = _lastSeenUtc.AddMilliseconds(1);

                    _lastSeenUtc = maxSeenUtc;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "ElasticsearchWatcher error");
                }

                await Task.Delay(POLL_DELAY, stoppingToken);
            }
        }

        private static object BuildQuery(DateTime sinceUtc)
        {
            return new
            {
                size = PAGE_SIZE,
                sort = new[]
                {
                    // process oldest-first within the page to advance the watermark deterministically
                    new Dictionary<string, object>
                    {
                        ["log_datetime"] = new { order = "asc" }
                    }
                },
                query = new
                {
                    range = new Dictionary<string, object>
                    {
                        // use 'gt' to avoid re-fetching items exactly equal to the last watermark
                        ["log_datetime"] = new
                        {
                            gt = sinceUtc.ToString("O")
                        }
                    }
                }
            };
        }

        private void EvictOldIds()
        {
            var now = DateTime.UtcNow;
            foreach (var kvp in _sentIds)
            {
                if (now - kvp.Value > SENT_ID_TTL)
                    _sentIds.TryRemove(kvp.Key, out _);
            }
        }

        private void AttachGptEnrichment(AiProcessedLog log)
        {
            try
            {
                if (log?.ai_analysis == null)
                    return;

                var raw = log.ai_analysis.GptEnrichmentRaw;
                if (string.IsNullOrWhiteSpace(raw))
                    return;

                var trimmed = raw.Trim();
                string json;

                if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
                {
                    json = trimmed;
                }
                else if (trimmed.StartsWith("\""))
                {
                    var inner = JsonSerializer.Deserialize<string>(trimmed);
                    if (string.IsNullOrWhiteSpace(inner))
                        return;
                    json = inner;
                }
                else
                {
                    return;
                }

                var enrichment = JsonSerializer.Deserialize<GptEnrichment>(
                    json,
                    new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                if (enrichment != null)
                    log.ai_analysis.GptEnrichment = enrichment;
            }
            catch
            {
                // ✅ swallow parsing issues
            }
        }
    }
}