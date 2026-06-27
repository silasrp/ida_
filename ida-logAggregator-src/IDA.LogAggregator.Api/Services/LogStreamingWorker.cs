using IDA.LogAggregator.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace IDA.LogAggregator.Api.Services
{
    public class LogStreamingWorker : BackgroundService
    {
        private readonly ElasticsearchService _es;
        private readonly IHubContext<LogStreamHub> _hub;
        private DateTime _lastSeenUtc = DateTime.Now.ToLocalTime().AddSeconds(-5);

        public LogStreamingWorker(
            ElasticsearchService es,
            IHubContext<LogStreamHub> hub)
        {
            _es = es;
            _hub = hub;
        }

        

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Optional: small startup delay so host finishes wiring
            await Task.Yield();

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // ✅ Pass cancellation token into ES call if your method supports it
                    var logs = await _es.GetLatestLogs(_lastSeenUtc);

                    if (logs is { Count: > 0 })
                    {
                        // ✅ Ensure deterministic order (asc) so cursor advances correctly
                        var ordered = logs
                            .OrderBy(l => l.Timestamp.ToLocalTime()) // Timestamp should already be UTC
                            .ToList();

                        // ✅ Send as a batch (preferred)
                        await _hub.Clients.All.SendAsync("ReceiveLogs", ordered, stoppingToken);

                        // ✅ Advance cursor to the newest timestamp (UTC)
                       // _lastSeenUtc = ordered[^1].Timestamp.ToLocalTime();
                            
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // ✅ Normal shutdown
                    break;
                }
                catch (Exception ex)
                {
                    // ✅ Log and continue (do NOT crash host)
                    Console.WriteLine($"Log streaming worker failed. Will retry. Exception: {ex}");
                    // Small backoff on failure
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }

                // ✅ Poll interval
                await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
            }
        }

    }
}
 