using IDAEsDummyDataGenerator.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace IDAEsDummyDataGenerator.Services
{
    public class ElasticsearchService
    {
        private readonly HttpClient _http;
        private readonly string _index;

        public ElasticsearchService(string baseUrl, string index)
        {
            _http = new HttpClient { BaseAddress = new Uri(baseUrl) };
            _index = index;
        }

        public async Task BulkInsertAsync(List<AiProcessedLog> logs)
        {
            var sb = new StringBuilder();

            foreach (var log in logs)
            {
                // ✅ IMPORTANT: specify index explicitly (more reliable)
                sb.AppendLine($@"{{ ""index"": {{ ""_index"": ""{_index}"" }} }}");

                // ✅ ensure compact JSON
                var json = JsonSerializer.Serialize(log);

                sb.AppendLine(json);
            }

            // ✅ very important: ensure newline at end
            sb.AppendLine();

            var content = new StringContent(sb.ToString(), Encoding.UTF8, "application/x-ndjson");

            var response = await _http.PostAsync("_bulk", content);

            var result = await response.Content.ReadAsStringAsync();

            Console.WriteLine("✅ BULK RESPONSE:");
            Console.WriteLine(result);

            // ✅ CRITICAL: detect partial failures
            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine("❌ Bulk request failed!");
            }

            if (result.Contains("\"errors\":true"))
            {
                Console.WriteLine("⚠️ Some documents failed to index!");
            }
        }
        public async Task DeleteDummyLogsAsync()
        {
            var body = @"{
        ""query"": {
            ""term"": {
                ""enviornment.keyword"": ""dummy""
            }
        }
    }";

            var content = new StringContent(body, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync($"{_index}/_delete_by_query", content);

            var result = await response.Content.ReadAsStringAsync();

            Console.WriteLine("✅ Deleted ONLY dummy logs:");
            Console.WriteLine(result);
        }

        public async Task DeleteAllAsync()
        {
            var body = @"{
        ""query"": {
            ""match_all"": {}
        }
    }";

            var content = new StringContent(body, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync($"{_index}/_delete_by_query", content);

            var result = await response.Content.ReadAsStringAsync();

            Console.WriteLine("✅ DELETE RESULT:");
            Console.WriteLine(result);
        }

        public async Task DeleteByTimeRangeAsync(int minutes)
        {
            var fromTime = DateTime.UtcNow.AddMinutes(-minutes).ToString("O");

            var body = $@"{{
        ""query"": {{
            ""range"": {{
                ""log_datetime"": {{
                    ""gte"": ""{fromTime}""
                }}
            }}
        }}
    }}";

            var content = new StringContent(body, Encoding.UTF8, "application/json");

            var response = await _http.PostAsync($"{_index}/_delete_by_query", content);

            var result = await response.Content.ReadAsStringAsync();

            Console.WriteLine("✅ DELETE (TIME RANGE) RESULT:");
            Console.WriteLine(result);
        }

    }

}
