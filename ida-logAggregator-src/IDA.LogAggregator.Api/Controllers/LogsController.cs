using Confluent.Kafka;
using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using Elastic.Clients.Elasticsearch.Requests;
using IDA.LogAggregator.Api.Hubs;
using IDA.LogAggregator.Api.Services;
using IDA.LogAggregator.Contracts.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using System.ComponentModel;
using System.Drawing;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace IDA.LogAggregator.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class LogsController : ControllerBase
{
   
    private readonly ElasticsearchClient _client;
    private readonly ElasticsearchService _es;

    private readonly IHubContext<LogStreamHub> _hub;
    public LogsController(IHubContext<LogStreamHub> hub, ElasticsearchService es)
    {
        var settings = new ElasticsearchClientSettings(new Uri("http://168.66.122.128:9200"));
        _client = new ElasticsearchClient(settings);
        _hub = hub;
        _es = es;
       // _search = search;

    }
    [HttpGet("aggregates")]
    public async Task<ActionResult<IReadOnlyList<TimeBucketCount>>> Aggregates(
       [FromQuery] DateTimeOffset? from,
       [FromQuery] DateTimeOffset? to,
       [FromQuery] string interval = "1m",
       CancellationToken ct = default)
       => Ok();
    [HttpPost("batch")]
    public async Task<IActionResult> PostBatch([FromBody] List<IDALogModel> logs)
    {
        var indexName = $"ida-logs-{DateTime.UtcNow:yyyy.MM.dd}";

        var response = await _client.BulkAsync(b => b
            .Index(indexName)
            .IndexMany(logs)
        );
        // 🔥 Send live logs to UI
        await _hub.Clients.All.SendAsync("ReceiveLogs", logs);
       
                

        if (response.Errors)
        {
            return StatusCode(500, "Bulk insert failed");
        }

        return Ok();
    }
    [HttpGet("search1")]
    public async Task<ActionResult<LogSearchResponse>> Search1(
         [FromQuery] string? query,
     string workstation = "",
     string level = "",
     DateTime? from = null,
     DateTime? to = null,
        [FromQuery] int size = 200,
       CancellationToken ct = default)
    {
        var must = new List<object>();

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

        if (!string.IsNullOrWhiteSpace(query))
        {
            must.Add(new
            {
                match = new
                {
                    message = new
                    {
                        query = query,
                        @operator = "and"
                    }
                }
            });
        }

        if (from != null || to != null)
        {
            must.Add(new
            {
                range = new Dictionary<string, object>
            {
                {
                    "@timestamp",
                    new
                    {
                        gte = from?.ToString("O"),
                        lte = to?.ToString("O")
                    }
                }
            }
            });
        }

        var esQuery = new
        {
            size = 100,
            query = new
            {
                @bool = new
                {
                    must
                }
            },
            sort = new[]
            {
            new Dictionary<string, object>
            {
                { "@timestamp", new { order = "desc" } }
            }
        }
        };

        var json = JsonSerializer.Serialize(esQuery);
        var response = await _http.PostAsync(
            "/ida-logs-*/_search",
            new StringContent(json, Encoding.UTF8, "application/json")
        );

        response.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var resp= doc.RootElement
                  .GetProperty("hits")
                  .GetProperty("hits")
                  .EnumerateArray()
                  .Select(h => h.GetProperty("_source")
                                .Deserialize<IDALogModel>()!)
                  .ToList();
        var items = resp.Select(src => Map(src)).ToList();
        //var items = resp.Hits.Select(h => Map(h.Source ?? new())).ToList();
        items.Reverse();
        //return new LogSearchResponse(resp.Total.Value ?? items.Count, items);
        return new LogSearchResponse(resp.Count(), items);
    }




    [HttpGet("search")]
    public async Task<ActionResult<LogSearchResponse>> Search(
         [FromQuery] string? query,
     string workstation = "",
     string level = "",
     DateTime? from = null,
     DateTime? to = null,
        [FromQuery] int size = 2000,
       CancellationToken ct = default)
    {
        var result = await _es.SearchAsync(query,workstation, level, from, to, size);
       
        return result;
    }
    

    private static readonly HttpClient _http = new HttpClient
    {
        BaseAddress = new Uri("http://localhost:9200")
    };

    private DateTime _lastRunTime = DateTime.UtcNow.AddHours(-2);

    private async Task<List<IDALogModel>> GetLatestLogs()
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
                    source.Timestamp = source.Timestamp.ToLocalTime();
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
        return null;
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
     private static DateTimeOffset? TryGetDate(Dictionary<string, object?> src, string dotted)
    {
        var o = TryGetObjectDotted(src, dotted);
        if (o is null) return null;
        if (o is DateTimeOffset dto) return dto;
        if (o is DateTime dt) return new DateTimeOffset(dt, TimeSpan.Zero);
        return DateTimeOffset.TryParse(o.ToString(), out var parsed) ? parsed : null;
    }

    private static string? TryGetStringDotted(Dictionary<string, object?> src, string dotted)
        => TryGetObjectDotted(src, dotted)?.ToString();

    private static object? TryGetObjectDotted(Dictionary<string, object?> src, string dotted)
    {
        var parts = dotted.Split('.');
        object? cur = src;
        foreach (var p in parts)
        {
            if (cur is Dictionary<string, object?> dict)
            {
                if (!dict.TryGetValue(p, out cur)) return null;
            }
            else if (cur is IDictionary<string, object?> any)
            {
                if (!any.TryGetValue(p, out cur)) return null;
            }
            else return null;
        }
        return cur;
    }
    //  [HttpGet("errors-per-minute")]
    //  public async Task<IActionResult> ErrorsPerMinute()
    //  {
    //      var response = await _client.SearchAsync<IDALogModel>(s => s
    //          .Index("ida-logs-*")
    //          .Size(0)
    //          .Query(q => q.Match(m => m.Field("level").Query("Error")))
    //          .Aggregations(a => a
    //              .DateHistogram("errors_per_minute", dh => dh
    //                  .Field("timestamp")
    //                  .FixedInterval("1m")
    //              )
    //          )
    //      );

    //      var buckets = response.Aggregations
    //          .GetDateHistogram("errors_per_minute")
    //          .Buckets;

    //      return Ok(buckets.Select(b => new
    //      {
    //          Time = b.Key,
    //          Count = b.DocCount
    //      }));
    //  }




}

