using System.Text.Json.Serialization;

namespace IDA.LogAggregator.Api
{
    public class IDALogModel
    {
        [JsonPropertyName("message")]
        public string Message { get; set; }

        [JsonPropertyName("workstation")]
        public string Workstation { get; set; }

        [JsonPropertyName("level")]
        public string Level { get; set; }

        [JsonPropertyName("@timestamp")]
        public DateTime Timestamp { get; set; }
    }


}

