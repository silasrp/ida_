using IDAEsDummyDataGenerator.Models;
using System.Text.Json;

namespace IDAEsDummyDataGenerator.Services
{
    public class LogGenerator
    {
        private readonly Random _random = new();
        private readonly string _severityMode;

        // ✅ Mixed severity messages (default)
        private readonly string[] _mixedMessages = new[]
        {
            "System initialized successfully",
            "User logged in successfully",
            "Unauthorized access attempt detected",
            "Timeout occurred while fetching data",
            "Application crashed due to exception",
            "Database query failed",
            "RecordLatency.RecordLatency = 25 ms",
            "ConfirmCachePushed: cache refreshed",
            "High latency observed in response",
            "Forbidden request received",
            "Disk read error occurred",
            "Authorization cache flushed",
            "WARNING: You are attempting to retrieve more data than is recommended. This limitation has been created to prevent memory exhaustion"
        };

        // ✅ CRITICAL only messages
        private readonly string[] _criticalMessages = new[]
        {
            "Application crashed due to exception",
            "Database query failed",
            "Disk read error occurred",
            "Connection pool exhausted",
            "Memory allocation failed",
            "Service crashed unexpectedly",
            "Critical system error detected",
            "Database connection timeout",
            "Unhandled exception in thread",
            "Fatal error: System shutdown required",
            "Critical resource unavailable",
            "Service dependency failure",
            "Configuration validation failed critically",
            "Network interface down",
            "Storage system failure detected",
            "CPU critical threshold exceeded",
            "Process termination forced",
            "System crash detected"
        };

        // ✅ Constructor: accept severity mode from config
        public LogGenerator(string severityMode = "mixed")
        {
            _severityMode = severityMode?.ToLower() ?? "mixed";
        }

        public List<string> GenerateWorkstations(int count)
        {
            return Enumerable.Range(1, count)
                .Select(i => $"VDI-{i:0000}")
                .ToList();
        }

        public AiProcessedLog GenerateLog(string workstation, int timeWindowMinutes)
        {
            // ✅ Select message pool based on mode
            var messages = _severityMode == "critical" ? _criticalMessages : _mixedMessages;
            var rawMessage = messages[_random.Next(messages.Length)];

            // ✅ CLEAN MESSAGE
            var message = rawMessage
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Trim();

            var (severity, category) = Classify(message);

            // ✅ BETTER TIMESTAMP DISTRIBUTION
            var logTime = DateTime.UtcNow
                .AddMinutes(-_random.Next(timeWindowMinutes))
                .AddSeconds(-_random.Next(0, 60))
                .AddMilliseconds(-_random.Next(0, 1000));

            return new AiProcessedLog
            {
                id = Guid.NewGuid().ToString(),
                workstation = workstation,
                log_datetime = logTime,
                message = message,
                enviornment = "dummy",
                ai_analysis = new AiAnalysis
                {
                    severity = severity,
                    category = category,
                    processed_datetime = DateTime.UtcNow,
                    gpt_enrichment = GetGpt(severity)
                }
            };
        }

        private object? GetGpt(string severity)
        {
            if (severity == "INFO" || severity == "WARNING")
                return null;

            var gptObject = new
            {
                summary = _severityMode == "critical"
                    ? "Critical system issue requiring immediate attention"
                    : "System generated issue",
                root_cause = _severityMode == "critical"
                    ? "System component failure detected"
                    : "Simulated root cause for testing",
                recommended_actions = _severityMode == "critical"
                    ? new[]
                    {
                        "Immediately check application logs",
                        "Restart affected service",
                        "Contact system administrator",
                        "Validate system configuration",
                        "Check resource availability"
                    }
                    : new[]
                    {
                        "Check application logs",
                        "Restart service",
                        "Validate configuration"
                    }
            };

            return JsonSerializer.Serialize(gptObject);
        }

        private (string severity, string category) Classify(string message)
        {
            // ✅ If critical mode, force all to CRITICAL
            if (_severityMode == "critical")
                return ("CRITICAL", "Unhandled application error");

            // ✅ Otherwise, use mixed classification logic
            var msg = message.ToLower();

            if (msg.Contains("recordlatency") || msg.Contains("confirmcachepushed"))
                return ("INFO", "Normal Operation log");

            if (msg.Contains("exception") || msg.Contains("error") || msg.Contains("failed") || msg.Contains("crash"))
                return ("CRITICAL", "Unhandled application error");

            if (msg.Contains("unauthorized") || msg.Contains("forbidden") || msg.Contains("auth"))
                return ("HIGH", "Authentication / authorization failure");

            if (msg.Contains("timeout") || msg.Contains("slow") || msg.Contains("latency") || msg.Contains("warning"))
                return ("WARNING", "Performance Issue");

            return ("INFO", "Normal Operation log");
        }
    }
}