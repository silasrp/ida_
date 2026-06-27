using Elastic.Clients.Elasticsearch;
using Elastic.Clients.Elasticsearch.Aggregations;
using Elastic.Clients.Elasticsearch.Core.Search;
using Elastic.Clients.Elasticsearch.QueryDsl;
using IDA.AIProcessed.Log.Api.Models;
using IDA.AIProcessed.Log.Api.Services;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Text.Json;


namespace IDA.AIProcessed.Log.Api.Controllers
{
     [ApiController]
     [Route("api/dashboard")]
    public class DashboardController : ControllerBase
    {
        private readonly ElasticsearchClient _es;
        private readonly HttpClient _http;
        private readonly ILogger<ElasticsearchWatcher> _logger;
        public DashboardController(ElasticsearchClient es, IHttpClientFactory factory, ILogger<ElasticsearchWatcher> logger)
        {
            _es = es;
            _http = factory.CreateClient("elasticsearch");
            _logger = logger;
        }

        [HttpGet("kpis")]
        public async Task<object> Kpis(string? workstation, string? timeRange)
        {
            var filterClauses = new List<object>();

            /* ✅ APPLY WORKSTATION FILTER */
            if (!string.IsNullOrWhiteSpace(workstation))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["workstation.keyword"] = workstation
                    }
                });
            }

            /* ✅ APPLY TIME RANGE FILTER */
            if (!string.IsNullOrWhiteSpace(timeRange))
            {
                DateTime utcNow = DateTime.UtcNow;
                DateTime fromTimeUtc = utcNow;

                switch (timeRange)
                {
                    case "1h":
                        fromTimeUtc = utcNow.AddHours(-1);
                        break;
                    case "24h":
                        fromTimeUtc = utcNow.AddHours(-24);
                        break;
                    case "7d":
                        fromTimeUtc = utcNow.AddDays(-7);
                        break;
                    case "30d":
                        fromTimeUtc = utcNow.AddDays(-30);
                        break;
                }

                filterClauses.Add(new
                {
                    range = new Dictionary<string, object>
                    {
                        ["log_datetime"] = new
                        {
                            gte = fromTimeUtc.ToString("O"),
                            lte = utcNow.ToString("O")
                        }
                    }
                });
            }

            var requestBody = new
            {
                size = 0,
                query = new
                {
                    @bool = new
                    {
                        filter = filterClauses
                    }
                },
                aggs = new
                {
                    sev = new
                    {
                        terms = new
                        {
                            field = "ai_analysis.severity.keyword",
                            size = 10
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var response = await _http.PostAsync(
                "ai-processed-logs/_search",
                new StringContent(json, Encoding.UTF8, "application/json")
            );

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var sevAgg = doc.RootElement
                .GetProperty("aggregations")
                .GetProperty("sev")
                .GetProperty("buckets");

            var buckets = sevAgg.EnumerateArray().ToList();

            // Helper method to safely get doc_count
            long GetDocCount(string key)
            {
                var bucket = buckets.FirstOrDefault(b => b.GetProperty("key").GetString() == key);
                if (bucket.ValueKind == JsonValueKind.Undefined)
                    return 0;
                return bucket.GetProperty("doc_count").GetInt64();
            }

            return new
            {
                total = buckets.Sum(b => b.GetProperty("doc_count").GetInt64()),
                critical = GetDocCount("CRITICAL"),
                high = GetDocCount("HIGH"),
                warnings = GetDocCount("WARNING"),
                info = GetDocCount("INFO")
            };
        }

        [HttpGet("filtercategory")]
        public async Task<IActionResult> FilterByCategory(string? workstation, string? timeRange)
        {
            var filterClauses = new List<object>();

            /* ✅ APPLY WORKSTATION FILTER */
            if (!string.IsNullOrWhiteSpace(workstation))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["workstation.keyword"] = workstation
                    }
                });
            }

            /* ✅ APPLY TIME RANGE FILTER */
            if (!string.IsNullOrWhiteSpace(timeRange))
            {
                DateTime utcNow = DateTime.UtcNow;
                DateTime fromTimeUtc = utcNow;

                switch (timeRange)
                {
                    case "1h":
                        fromTimeUtc = utcNow.AddHours(-1);
                        break;
                    case "24h":
                        fromTimeUtc = utcNow.AddHours(-24);
                        break;
                    case "7d":
                        fromTimeUtc = utcNow.AddDays(-7);
                        break;
                    case "30d":
                        fromTimeUtc = utcNow.AddDays(-30);
                        break;
                }

                filterClauses.Add(new
                {
                    range = new Dictionary<string, object>
                    {
                        ["log_datetime"] = new
                        {
                            gte = fromTimeUtc.ToString("O"),
                            lte = utcNow.ToString("O")
                        }
                    }
                });
            }

            var requestBody = new
            {
                size = 0,
                query = new
                {
                    @bool = new
                    {
                        filter = filterClauses
                    }
                },
                aggs = new
                {
                    categories = new
                    {
                        terms = new
                        {
                            field = "ai_analysis.category.keyword",
                            size = 10
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var response = await _http.PostAsync(
                "ai-processed-logs/_search",
                new StringContent(json, Encoding.UTF8, "application/json")
            );

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var buckets = doc.RootElement
                .GetProperty("aggregations")
                .GetProperty("categories")
                .GetProperty("buckets");

            var result = buckets.EnumerateArray().Select(b => new
            {
                key = b.GetProperty("key").GetString(),
                count = b.GetProperty("doc_count").GetInt32()
            }).ToList();

            return Ok(result);
        }

        [HttpGet("filterseverity")]
        public async Task<IActionResult> FilterBySeverity(string? workstation, string? timeRange)
        {
            var filterClauses = new List<object>();

            /* ✅ APPLY WORKSTATION FILTER */
            if (!string.IsNullOrWhiteSpace(workstation))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["workstation.keyword"] = workstation
                    }
                });
            }

            /* ✅ APPLY TIME RANGE FILTER */
            if (!string.IsNullOrWhiteSpace(timeRange))
            {
                DateTime utcNow = DateTime.UtcNow;
                DateTime fromTimeUtc = utcNow;

                switch (timeRange)
                {
                    case "1h":
                        fromTimeUtc = utcNow.AddHours(-1);
                        break;
                    case "24h":
                        fromTimeUtc = utcNow.AddHours(-24);
                        break;
                    case "7d":
                        fromTimeUtc = utcNow.AddDays(-7);
                        break;
                    case "30d":
                        fromTimeUtc = utcNow.AddDays(-30);
                        break;
                }

                filterClauses.Add(new
                {
                    range = new Dictionary<string, object>
                    {
                        ["log_datetime"] = new
                        {
                            gte = fromTimeUtc.ToString("O"),
                            lte = utcNow.ToString("O")
                        }
                    }
                });
            }

            var requestBody = new
            {
                size = 0,
                query = new
                {
                    @bool = new
                    {
                        filter = filterClauses
                    }
                },
                aggs = new
                {
                    severities = new
                    {
                        terms = new
                        {
                            field = "ai_analysis.severity.keyword",
                            size = 10
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var response = await _http.PostAsync(
                "ai-processed-logs/_search",
                new StringContent(json, Encoding.UTF8, "application/json")
            );

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var buckets = doc.RootElement
                .GetProperty("aggregations")
                .GetProperty("severities")
                .GetProperty("buckets");

            var result = buckets.EnumerateArray().Select(b => new
            {
                key = b.GetProperty("key").GetString(),
                count = b.GetProperty("doc_count").GetInt32()
            }).ToList();

            return Ok(result);
        }

        [HttpGet("activity")]
        public async Task<IActionResult> Activity(string? severity)
        {
            var filterClauses = new List<object>();

            /* ✅ APPLY SEVERITY FILTER */
            if (!string.IsNullOrWhiteSpace(severity))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["ai_analysis.severity.keyword"] = severity
                    }
                });
            }

            var requestBody = new
            {
                size = 0,
                query = new
                {
                    @bool = new
                    {
                        filter = filterClauses
                    }
                },
                aggs = new
                {
                    workstations = new
                    {
                        terms = new
                        {
                            field = "workstation.keyword",
                            size = 10
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);

            var response = await _http.PostAsync(
                "ai-processed-logs/_search",
                new StringContent(json, Encoding.UTF8, "application/json")
            );

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode((int)response.StatusCode);
            }

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var buckets = doc.RootElement
                .GetProperty("aggregations")
                .GetProperty("workstations")
                .GetProperty("buckets");

            /* ✅ ✅ FIX: MATERIALIZE WITH ToList() */
            var result = buckets.EnumerateArray().Select(b => new
            {
                workstation = b.GetProperty("key").GetString(),
                count = b.GetProperty("doc_count").GetInt32()
            }).ToList();   // ✅ CRITICAL FIX

            return Ok(result);
        }


        [HttpGet("workstations")]
        public async Task<IActionResult> GetWorkstations()
        {
            var requestBody = new
            {
                size = 0,
                aggs = new
                {
                    workstations = new
                    {
                        terms = new
                        {
                            field = "workstation.keyword",
                            size = 1000   // ✅ increase if needed
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync("ai-processed-logs/_search", content);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                return StatusCode((int)response.StatusCode, error);
            }

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var buckets = doc.RootElement
                .GetProperty("aggregations")
                .GetProperty("workstations")
                .GetProperty("buckets");

            var list = buckets.EnumerateArray()
                .Select(b => b.GetProperty("key").GetString())
                .Where(x => x != null)
                .ToList();

            return Ok(list);
        }


        //        // LOG ACTIVITY CHART
        //        [HttpGet("activity")]
        //        public async Task<IEnumerable<object>> Activity()
        //        {
        //            var response = await _es.SearchAsync<AiProcessedLog>(s => s
        //                .Index("ai-processed-logs")
        //                .Size(0)

        //.Aggregations(a => a
        //    .Add("timeline", agg => agg
        //        .AutoDateHistogram(adh => adh
        //            .Field("log_datetime")
        //            .Buckets(200) // you control max buckets
        //            .TimeZone("America/New_York")
        //        )
        //    )
        //)

        //            );

        //            if (!response.IsValidResponse || response.Aggregations == null)
        //                return Enumerable.Empty<object>();

        //            if (!response.Aggregations.TryGetValue("timeline", out var agg))
        //                return Enumerable.Empty<object>();

        //            var timeline = agg as AutoDateHistogramAggregate;
        //            if (timeline?.Buckets == null)
        //                return Enumerable.Empty<object>();

        //            return timeline.Buckets.Select(b => new
        //            {
        //                time = b.KeyAsString,
        //                count = b.DocCount 
        //            });
        //        }
        [HttpGet("logs")]
        public async Task<IActionResult> Logs(
    string? workstation,
    string? severity,
    string? search,
    string? timeRange,   // ✅ NEW PARAM
    int page = 1,
    int pageSize = 10)
        {
            _logger.LogInformation(
                "GET /logs called: Workstation={Workstation}, Severity={Severity}, Search={Search}, TimeRange={TimeRange}, Page={Page}, PageSize={PageSize}",
                workstation ?? "null",
                severity ?? "null",
                search ?? "null",
                timeRange ?? "null",
                page,
                pageSize
            );

            var from = (page - 1) * pageSize;

            var filterClauses = new List<object>();
            var mustClauses = new List<object>();

            /* -------------------------------------------------
             * ✅ TIME RANGE FILTER (NEW)
             * -------------------------------------------------*/
            if (!string.IsNullOrWhiteSpace(timeRange))
            {
                DateTime utcNow = DateTime.UtcNow;
                DateTime fromTimeUtc = utcNow;

                switch (timeRange)
                {
                    case "1h":
                        fromTimeUtc = utcNow.AddHours(-1);
                        break;

                    case "24h":
                        fromTimeUtc = utcNow.AddHours(-24);
                        break;

                    case "7d":
                        fromTimeUtc = utcNow.AddDays(-7);
                        break;

                    case "30d":
                        fromTimeUtc = utcNow.AddDays(-30);
                        break;
                }

                filterClauses.Add(new
                {
                    range = new Dictionary<string, object>
                    {
                        ["log_datetime"] = new
                        {
                            gte = fromTimeUtc.ToString("O"),  // ✅ ISO UTC
                            lte = utcNow.ToString("O")
                        }
                    }
                });
            }

            /* -------------------------------------------------
             * ✅ WORKSTATION FILTER
             * -------------------------------------------------*/
            if (!string.IsNullOrWhiteSpace(workstation))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["workstation.keyword"] = workstation
                    }
                });
            }

            /* -------------------------------------------------
             * ✅ SEVERITY FILTER
             * -------------------------------------------------*/
            if (!string.IsNullOrWhiteSpace(severity))
            {
                filterClauses.Add(new
                {
                    term = new Dictionary<string, object>
                    {
                        ["ai_analysis.severity.keyword"] = severity
                    }
                });
            }

            /* -------------------------------------------------
             * ✅ SEARCH (FULL TEXT)
             * -------------------------------------------------*/
            if (!string.IsNullOrWhiteSpace(search))
            {
                mustClauses.Add(new
                {
                    multi_match = new
                    {
                        query = search,
                        fields = new[]
                        {
                    "message",
                    "ai_analysis.category",
                    "ai_analysis.gpt_enrichment"
                }
                    }
                });
            }

            /* -------------------------------------------------
             * ✅ FINAL ES QUERY
             * -------------------------------------------------*/
            var requestBody = new
            {
                from,
                size = pageSize,
                sort = new[]
                {
            new Dictionary<string, object>
            {
                ["log_datetime"] = new { order = "desc" }
            }
        },
                query = new
                {
                    @bool = new
                    {
                        filter = filterClauses,
                        must = mustClauses
                    }
                }
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync("ai-processed-logs/_search", content);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                return StatusCode((int)response.StatusCode, error);
            }

            using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var root = doc.RootElement;

            var total = root
                .GetProperty("hits")
                .GetProperty("total")
                .GetProperty("value")
                .GetInt64();

            var results = new List<AiProcessedLog>();

            foreach (var hit in root.GetProperty("hits").GetProperty("hits").EnumerateArray())
            {
                var id = hit.GetProperty("_id").GetString();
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

                AttachGptEnrichment(log);

                results.Add(log);
            }

            return Ok(new
            {
                total,
                data = results
            });
        }

        //[HttpGet("logs")]
        //public async Task<IActionResult> Logs(
        //   string? workstation,
        //   string? severity,
        //   string? search,
        //   int page = 1,
        //   int pageSize = 10)
        //{

        //    _logger.LogInformation(
        //            "GET /logs called with parameters: Workstation={Workstation}, Severity={Severity}, Search={Search}, Page={Page}, PageSize={PageSize}",
        //            workstation ?? "null",
        //            severity ?? "null",
        //            search ?? "null",
        //            page,
        //            pageSize
        //        );

        //    var from = (page - 1) * pageSize;

        //    var filterClauses = new List<object>();
        //    var mustClauses = new List<object>();

        //    // ✅ Exact filter: workstation
        //    if (!string.IsNullOrWhiteSpace(workstation))
        //    {
        //        filterClauses.Add(new
        //        {
        //            term = new Dictionary<string, object>
        //            {
        //                ["workstation.keyword"] = workstation
        //            }
        //        });
        //    }

        //    // ✅ Exact filter: severity
        //    if (!string.IsNullOrWhiteSpace(severity))
        //    {
        //        filterClauses.Add(new
        //        {
        //            term = new Dictionary<string, object>
        //            {
        //                ["ai_analysis.severity.keyword"] = severity
        //            }
        //        });
        //    }

        //    // ✅ Full‑text search (message + AI fields)
        //    if (!string.IsNullOrWhiteSpace(search))
        //    {
        //        mustClauses.Add(new
        //        {
        //            multi_match = new
        //            {
        //                query = search,
        //                fields = new[]
        //                {
        //            "message",
        //            "ai_analysis.category",
        //            "ai_analysis.gpt_enrichment"
        //        }
        //            }
        //        });
        //    }

        //    var requestBody = new
        //    {
        //        from,
        //        size = pageSize,
        //        sort = new[]
        //        {
        //    new Dictionary<string, object>
        //    {
        //        ["log_datetime"] = new { order = "desc" }
        //    }
        //},
        //        query = new
        //        {
        //            @bool = new
        //            {
        //                filter = filterClauses,
        //                must = mustClauses
        //            }
        //        }
        //    };

        //    var json = JsonSerializer.Serialize(requestBody);
        //    var content = new StringContent(json, Encoding.UTF8, "application/json");

        //    var response = await _http.PostAsync("ai-processed-logs/_search", content);

        //    if (!response.IsSuccessStatusCode)
        //    {
        //        var error = await response.Content.ReadAsStringAsync();
        //        return StatusCode((int)response.StatusCode, error);
        //    }

        //    using var stream = await response.Content.ReadAsStreamAsync();
        //    using var doc = await JsonDocument.ParseAsync(stream);

        //    var root = doc.RootElement;

        //    // ✅ Total hits
        //    var total = root
        //        .GetProperty("hits")
        //        .GetProperty("total")
        //        .GetProperty("value")
        //        .GetInt64();

        //    var results = new List<AiProcessedLog>();

        //    foreach (var hit in root.GetProperty("hits").GetProperty("hits").EnumerateArray())
        //    {
        //        var id = hit.GetProperty("_id").GetString();   // ✅ ES id
        //        var sourceJson = hit.GetProperty("_source").GetRawText();

        //        var log = JsonSerializer.Deserialize<AiProcessedLog>(
        //            sourceJson,
        //            new JsonSerializerOptions
        //            {
        //                PropertyNameCaseInsensitive = true
        //            }
        //        );

        //        if (log == null)
        //            continue;

        //        log.id = id;   // ✅ attach id
        //        // ✅ Safe GPT enrichment attach
        //        AttachGptEnrichment(log);

        //        results.Add(log);
        //    }

        //    return Ok(new
        //    {
        //        total,
        //        data = results
        //    });
        //}
        [NonAction]
        public void AttachGptEnrichment(AiProcessedLog log)
        {
            if (log?.ai_analysis == null)
                return;

            var raw = log.ai_analysis.GptEnrichmentRaw;

            if (string.IsNullOrWhiteSpace(raw))
                return;

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            try
            {
                string jsonToParse;
                var trimmed = raw.Trim();

                // Case 1: Already JSON object or array
                if (trimmed.StartsWith("{") || trimmed.StartsWith("["))
                {
                    jsonToParse = trimmed;
                }
                // Case 2: Double-encoded JSON string
                else if (trimmed.StartsWith("\""))
                {
                    jsonToParse = JsonSerializer.Deserialize<string>(trimmed, options);

                    if (string.IsNullOrWhiteSpace(jsonToParse))
                        return;
                }
                else
                {
                    // Unknown or unsupported format → ignore safely
                    return;
                }

                // ✅ Final deserialize with full protection
                log.ai_analysis.GptEnrichment =
                    JsonSerializer.Deserialize<GptEnrichment>(jsonToParse, options);
            }
            catch (Exception ex)
            {
                // ✅ NEVER throw from here
                // Log only – do not break API response
                _logger.LogCritical(
                    $"GPT enrichment parse failed: {ex.Message}\nRaw payload:\n{raw}"
                );

                log.ai_analysis.GptEnrichment = null;
            }
        }
        //// LOG TABLE (HTTP CLIENT)
        //[HttpGet("logs")]
        //public async Task<IActionResult> Logs(
        //    string? workstation,
        //    string? severity,
        //    int page = 1,
        //    int pageSize = 25)
        //{
        //    var from = (page - 1) * pageSize;

        //    var filters = new List<object>();

        //    if (!string.IsNullOrWhiteSpace(workstation))
        //    {
        //        filters.Add(new
        //        {
        //            term = new Dictionary<string, object>
        //            {
        //                ["workstation.keyword"] = workstation
        //            }
        //        });
        //    }

        //    if (!string.IsNullOrWhiteSpace(severity))
        //    {
        //        filters.Add(new
        //        {
        //            term = new Dictionary<string, object>
        //            {
        //                ["ai_analysis.severity.keyword"] = severity
        //            }
        //        });
        //    }

        //    var requestBody = new
        //    {
        //        from,
        //        size = pageSize,
        //        sort = new[]
        //        {
        //        new Dictionary<string, object>
        //        {
        //            ["log_datetime"] = new { order = "desc" }
        //        }
        //    },
        //        query = new
        //        {
        //            @bool = new
        //            {
        //                filter = filters
        //            }
        //        }
        //    };

        //    var json = JsonSerializer.Serialize(requestBody);
        //    var content = new StringContent(json, Encoding.UTF8, "application/json");

        //    var response = await _http.PostAsync("ai-processed-logs/_search", content);

        //    if (!response.IsSuccessStatusCode)
        //    {
        //        var error = await response.Content.ReadAsStringAsync();
        //        return StatusCode((int)response.StatusCode, error);
        //    }

        //    using var stream = await response.Content.ReadAsStreamAsync();
        //    using var doc = await JsonDocument.ParseAsync(stream);

        //    var root = doc.RootElement;

        //    // ✅ total hits (ES 8.x format)
        //    var total = root
        //        .GetProperty("hits")
        //        .GetProperty("total")
        //        .GetProperty("value")
        //        .GetInt64();

        //    var data = root
        //        .GetProperty("hits")
        //        .GetProperty("hits")
        //        .EnumerateArray()
        //        .Select(h => h.GetProperty("_source"))
        //        .ToList();



        //    //var result = aiAnalysis.Select(l => new AiProcessedLog
        //    //{
        //    //    log_datetime = l.Timestamp,
        //    //    workstation = l.Workstation,
        //    //    message = l.Message,
        //    //    ai_analysis = JsonSerializer.Deserialize<AiAnalysisDto>(
        //    //            l.AiAnalysisJson
        //    //        )
        //    //});


        //    return Ok(new
        //    {
        //        total,
        //        data
        //    });
        //}





        [HttpGet("log")]
        public async Task<ActionResult<AiProcessedLog>> GetLog(string id)
        {
            var response = await _es.GetAsync<AiProcessedLog>(id, g => g
                .Index("ai-processed-logs")
            );

            if (!response.Found || response.Source == null)
                return NotFound($"Log with id '{id}' not found");

            var log = response.Source;

            // ✅ IMPORTANT: attach parsed GPT enrichment
            AttachGptEnrichment(log);

            return Ok(log);
        }



    }
}
