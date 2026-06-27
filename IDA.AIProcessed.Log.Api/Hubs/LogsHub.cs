using Microsoft.AspNetCore.SignalR;

namespace IDA.AIProcessed.Log.Api.Hubs
{
    public class LogsHub : Hub
    {
        public async Task JoinDashboard()
        {
            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                "dashboard"
            );
        }
    }
}

