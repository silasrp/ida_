using Elastic.Clients.Elasticsearch.Nodes;
using Elastic.Clients.Elasticsearch.QueryDsl;
using IDA.LogAggregator.Contracts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Text;
using System.Text.Json;

namespace IDA.LogAggregator.Api.Services
{
    public class ElasticsearchService
    {
        private readonly HttpClient _http;
        private const string Index = "ida-logs-*";

        public ElasticsearchService(HttpClient http, IConfiguration cfg)
        {
            _http = http;
            _http.BaseAddress = new Uri("http://168.66.122.128:9200/");
        }

        // ✅ Get logs newer than last timestamp
        public async Task<List<IDALogModel>> GetLatestLogs(DateTime _lastRunTime)
        {
            try
            {
                var esQuery = new
                {
                    size = 50,
                    query = new
                    {
                        range = new Dictionary<string, object>
            {
                {
                    "@timestamp",
                    new
                    {
                        gte = _lastRunTime.ToString("O")
                    }
                }
            }
                    },
                    sort = new[]
                    {
            new Dictionary<string, object>
            {
                {
                    "@timestamp",
                    new { order = "desc" }
                }
            }
        }
                };

                var json = JsonSerializer.Serialize(esQuery);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await _http.PostAsync("/ida-logs-*/_search", content);
                response.EnsureSuccessStatusCode();

                using var stream = await response.Content.ReadAsStreamAsync();
                using var doc = await JsonDocument.ParseAsync(stream);

                var hits = doc.RootElement
                              .GetProperty("hits")
                              .GetProperty("hits");

                var result = new List<IDALogModel>();

                foreach (var hit in hits.EnumerateArray())
                {
                    var source = hit.GetProperty("_source")
                                    .Deserialize<IDALogModel>();

                    if (source != null)
                    {
                        //source.Timestamp = source.Timestamp.ToLocalTime();
                        result.Add(source);
                        _lastRunTime = source.Timestamp.ToLocalTime(); // advance cursor
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                throw ex;
            }
            return new List<IDALogModel>();
        }
        public async Task<List<IDALogModel>> GetLatestLogsAsync(DateTime lastSeenUtc, CancellationToken ct)
        {
            // ✅ Always use UTC in query
            if (lastSeenUtc.Kind != DateTimeKind.Utc)
                lastSeenUtc = lastSeenUtc.ToUniversalTime();

            var esQuery = new
            {
                size = 200, // increase if needed
                query = new
                {
                    range = new Dictionary<string, object>
                {
                    {
                        "@timestamp",
                        new
                        {
                            gt = lastSeenUtc.ToString("O") // ✅ STRICTLY GREATER THAN
                        }
                    }
                }
                },
                sort = new object[]
                {
                new Dictionary<string, object>
                {
                    { "@timestamp", new { order = "asc" } } // ✅ ASC for cursor streaming
                }
                },
                _source = new[] { "@timestamp", "level", "message", "workstation", "source", "log_type" }
            };

            var json = JsonSerializer.Serialize(esQuery);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await _http.PostAsync("/ida-logs-*/_search", content, ct);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

            var hits = doc.RootElement.GetProperty("hits").GetProperty("hits");

            var result = new List<IDALogModel>();

            foreach (var hit in hits.EnumerateArray())
            {
                var source = hit.GetProperty("_source").Deserialize<IDALogModel>();
                if (source != null)
                {
                    // ✅ Ensure timestamp is UTC
                    source.Timestamp = source.Timestamp.Kind == DateTimeKind.Utc
                        ? source.Timestamp
                        : source.Timestamp.ToUniversalTime();

                    result.Add(source);
                }
            }

            return result;
        }

        // ✅ Search API
        [HttpGet("search")]
        public async Task<ActionResult<LogSearchResponse>> SearchAsync(
          string? query,
     string? workstation = "",
     string? level = "",
     DateTime? from = null,
     DateTime? to = null,
        int size = 0
       )
        {
            var must = new List<object>();
            var should = new List<object>();

            if (!string.IsNullOrWhiteSpace(workstation))
            {
                must.Add(new
                {
                    term = new Dictionary<string, object>
            {
                { "workstation.keyword", workstation }
            }
                });
            }

            if (!string.IsNullOrWhiteSpace(level))
            {
                must.Add(new
                {
                    term = new Dictionary<string, object>
            {
                { "level.keyword", level }
            }
                });
            }
            // Optional time range filter
            if (from != null || to != null)
            {
                must.Add(new
                {
                    range = new Dictionary<string, object>
                    {
                        ["@timestamp"] = new
                        {
                            gte = from?.ToString("O"),
                            lte = to?.ToString("O")
                        }
                    }
                });
            }

            // Contains textbox -> OR across multiple fields
            if (!string.IsNullOrWhiteSpace(query))
            {
                // 1) message full text
                should.Add(new
                {
                    match = new
                    {
                        message = new
                        {
                            query = query,
                            @operator = "and" // C# keyword fix: @operator
                        }
                    }
                });

                // 2) workstation exact
                should.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["workstation"] = query
                    }
                });

                // 3) level exact
                should.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["level"] = query
                    }
                });
            }

            // Build final query
            object queryObj;

            if (should.Count > 0)
            {
                queryObj = new
                {
                    @bool = new
                    {
                        must,
                        should,
                        minimum_should_match = 1
                    }
                };
            }
            else
            {
                // No contains -> just must filters (or match_all if empty)
                queryObj = must.Count > 0
                    ? new { @bool = new { must } }
                    : new { match_all = new { } };
            }

            var esQuery = new
            {
                size = size,
                query = queryObj,
                sort = new object[]
                {
               new Dictionary<string, object>
               {
                   ["@timestamp"] = new { order = "desc" }
               }
                },
                _source = new[] { "@timestamp", "level", "message", "workstation", "source" }
            };

            var json = JsonSerializer.Serialize(esQuery);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var resp = await _http.PostAsync("/ida-logs-*/_search", content);
            resp.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());

            var hits = doc.RootElement
                .GetProperty("hits")
                .GetProperty("hits")
                .EnumerateArray();

            var results = new List<IDALogModel>();

            foreach (var hit in hits)
            {
                var model = hit.GetProperty("_source").Deserialize<IDALogModel>();
                if (model != null) results.Add(model);
            }

            //return results;

            var items = results.Select(src => Map(src)).ToList();
            //var items = resp.Hits.Select(h => Map(h.Source ?? new())).ToList();
            items.Reverse();
            //return new LogSearchResponse(resp.Total.Value ?? items.Count, items);
            return new LogSearchResponse(items.Count, items);
        }
        private static LogEventDto Map(IDALogModel src)
        {
            var ts = src.Timestamp;//TryGetDate(src.Timestamp.ToString(), "timestamp") ?? DateTimeOffset.UtcNow;
            var level = src.Level;//TryGetStringDotted(src.Level, "log.level") ?? TryGetStringDotted(src.Level, "level") ?? "INFO";
            var message = src.Message;// TryGetStringDotted(src, "message") ?? "";
            var host = src.Workstation;//TryGetStringDotted(src, "workstation") ?? "unknown";
            var source = src.Workstation;//TryGetStringDotted(src, "event.dataset") ?? TryGetStringDotted(src, "log.file.path") ?? "app";
            var corr = "0";//TryGetStringDotted(src, "correlation.id");
            return new LogEventDto(ts, level, message, host, source, corr, null);
        }
    }
}

