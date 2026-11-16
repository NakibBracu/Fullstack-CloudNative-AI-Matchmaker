using Microsoft.AspNetCore.SignalR;

namespace API.SignalR
{
    /// <summary>
    /// Every few seconds, cancels calls that rang for too long (VideoCallTracker.RingTimeout)
    /// and tells both people, so the caller's "Calling..." screen and the recipient's
    /// "Incoming call" dialog never stay up forever.
    /// </summary>
    public class VideoCallTimeoutService(
        VideoCallTracker videoCalls,
        IHubContext<PresenceHub> presenceHub,
        ILogger<VideoCallTimeoutService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    foreach (var call in videoCalls.RemoveExpired())
                    {
                        if (call.Status != VideoCallStatus.Ringing) continue; // accepted: silent cleanup

                        var connections = (await PresenceTracker.GetConnectionsForUser(call.CallerId))
                            .Concat(await PresenceTracker.GetConnectionsForUser(call.RecipientId)).ToList();
                        if (connections.Count > 0)
                            await presenceHub.Clients.Clients(connections).SendAsync("VideoCallEnded",
                                new { callId = call.CallId, endedBy = (string?)null, reason = "timeout" },
                                stoppingToken);

                        logger.LogInformation("Video call {CallId} timed out without an answer.", call.CallId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Never let one failed send stop the timer for every future call.
                    logger.LogWarning(ex, "Video call timeout sweep failed.");
                }
            }
        }
    }
}
