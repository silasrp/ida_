using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.QueryDsl;
using IDA.LogAggregator.Contracts.Models;
using Elastic.Clients.Elasticsearch.Aggregations;
namespace IDA.LogAggregator.Api.Services;

public sealed class ElasticLogSearchService : ILogSearchService
{
    private readonly ElasticsearchClient _client;
    private readonly string _index;

    public ElasticLogSearchService(ElasticsearchClient client, IConfiguration cfg)
    {
        _client = client;
        _index = cfg["Elastic:IndexPattern"] ?? "IDA-logs-*";
    }

    public async Task<LogSearchResponse> SearchAsync(LogSearchRequest request, CancellationToken ct)
    {
        var must = new List<Query>();

        if (!string.IsNullOrWhiteSpace(request.Query))
            must.Add(new QueryStringQuery { Query = request.Query, Fields = new[] { "message", "host.name", "log.level", "log.logger", "user.name", "IDA.domain_user" } });

        if (!string.IsNullOrWhiteSpace(request.Level))
            must.Add(new TermQuery("log.level.keyword") { Value = request.Level });

        if (!string.IsNullOrWhiteSpace(request.Host))
            must.Add(new TermQuery("host.name.keyword") { Value = request.Host });

        if (request.From is not null || request.To is not null)
            must.Add(new DateRangeQuery("@timestamp") { Gte = request.From?.UtcDateTime, Lte = request.To?.UtcDateTime });

        Query? q = must.Count switch { 0 => null, 1 => must[0], _ => new BoolQuery { Must = must } };

        var resp = await _client.SearchAsync<Dictionary<string, object?>>(s => s
            .Index(_index)
            .Query(q)
            .Size(request.Size)
            .Sort(so => so.Field("@timestamp", f => f.Order(Elastic.Clients.Elasticsearch.SortOrder.Desc))), ct);

        var items = resp.Hits.Select(h => Map(h.Source ?? new())).ToList();
        items.Reverse();
        //return new LogSearchResponse(resp.Total.Value ?? items.Count, items);
        return new LogSearchResponse(resp.Total, items);
    }

    public async Task<IReadOnlyList<TimeBucketCount>> AggregateCountsAsync(DateTimeOffset? from, DateTimeOffset? to, string interval, CancellationToken ct)
    {
        var must = new List<Query>();
        if (from is not null || to is not null)
            must.Add(new DateRangeQuery("@timestamp") { Gte = from?.UtcDateTime, Lte = to?.UtcDateTime });

        Query? q = must.Count switch { 0 => null, 1 => must[0], _ => new BoolQuery { Must = must } };

        //var resp = await _client.SearchAsync<Dictionary<string, object?>>(s => s
        //    .Index(_index)
        //    .Query(q)
        //    .Size(0)
        //    .Aggregations(a => a.Add("per_interval", ag => ag
        //        .DateHistogram(dh => dh.Field("@timestamp").FixedInterval(interval)
        //            .Aggregations(aa => aa.Add("by_level", sub => sub.Terms(t => t.Field("log.level.keyword").Size(10)))))), ct));
        var resp = await _client.SearchAsync<Dictionary<string, object?>>(s => s
    .Index("IDA-logs-*")
    .Size(0)
    .Aggregations(a => a
        .Add("per_interval", agg => agg
            .DateHistogram(dh => dh
                .Field("@timestamp")
                .FixedInterval("1m")
            )
            .Aggregations(aa => aa
                .Add("by_level", sub => sub
                    .Terms(t => t
                        .Field("log.level.keyword")
                        .Size(10)
                    )
                )
            )
        )
    )
);


        var buckets = resp.Aggregations?.GetDateHistogram("per_interval")?.Buckets;
        var list = new List<TimeBucketCount>();
        if (buckets is null) return list;

        foreach (var b in buckets)
        {
            var byLevelAgg = b.Aggregations.GetStringTerms("by_level");
            var dict = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (byLevelAgg?.Buckets is not null)
                foreach (var lb in byLevelAgg.Buckets)
                    if (lb.Key !="")
                    {
                        var key = lb.Key.ToString(); // Convert FieldValue to string
                        dict[key] = lb.DocCount; // Use the string key in the dictionary
                    }

            // if (lb.Key is not null) dict[lb.Key] = lb.DocCount ?? 0;

            list.Add(new TimeBucketCount(DateTimeOffset.FromUnixTimeMilliseconds(b.Key), b.DocCount , dict));
        }

        return list;
    }

    private static LogEventDto Map(Dictionary<string, object?> src)
    {
        var ts = TryGetDate(src, "@timestamp") ?? DateTimeOffset.UtcNow;
        var level = TryGetStringDotted(src, "log.level") ?? TryGetStringDotted(src, "level") ?? "INFO";
        var message = TryGetStringDotted(src, "message") ?? "";
        var host = TryGetStringDotted(src, "host.name") ?? "unknown";
        var source = TryGetStringDotted(src, "event.dataset") ?? TryGetStringDotted(src, "log.file.path") ?? "app";
        var corr = TryGetStringDotted(src, "correlation.id");
        return new LogEventDto(ts, level, message, host, source, corr, src);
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
}

