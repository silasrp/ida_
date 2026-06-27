using Swashbuckle.AspNetCore.Annotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IDA.AIProcessed.Log.Api.Models
{
    public class AiProcessedLog
    {
        public string id { get; set; }   // ✅ Elasticsearch _id
        public string workstation { get; set; }
        public DateTime log_datetime { get; set; }
        public string message { get; set; }
        public AiAnalysis ai_analysis { get; set; }

    }
    public class AiAnalysis
    {
        public string severity { get; set; }
        public string category { get; set; }
        public DateTime processed_datetime { get; set; }
        
        // 👇 MUST be string, not object
        [JsonPropertyName("gpt_enrichment")]
        public string? GptEnrichmentRaw { get; set; }


        // 🔹 Parsed & attached later
        [JsonPropertyName("gptEnrichment")]
        public GptEnrichment? GptEnrichment
        {
            get; set;
                }
    
    }
        public class GptEnrichment
    {
        public string summary { get; set; }
        public string root_cause { get; set; }

        [JsonPropertyName("recommended_actions")]
        [JsonConverter(typeof(StringOrArrayConverter))]
        public List<string> RecommendedActions { get; set; } = new();

    }
    public class StringOrArrayConverter : JsonConverter<List<string>>
    {
        public override List<string> Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            var list = new List<string>();

            if (reader.TokenType == JsonTokenType.String)
            {
                var value = reader.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                    list.Add(value);
            }
            else if (reader.TokenType == JsonTokenType.StartArray)
            {
                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.EndArray)
                        break;

                    if (reader.TokenType == JsonTokenType.String)
                        list.Add(reader.GetString());
                }
            }
            else if (reader.TokenType == JsonTokenType.Null)
            {
                return list;
            }
            else
            {
                throw new JsonException($"Unexpected token {reader.TokenType}");
            }

            return list;
        }

        public override void Write(
            Utf8JsonWriter writer,
            List<string> value,
            JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            foreach (var item in value)
                writer.WriteStringValue(item);
            writer.WriteEndArray();
        }
    }


}
