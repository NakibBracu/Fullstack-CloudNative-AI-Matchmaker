using API.Extensions;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API.SignalR
{
    [Authorize]
    public class PresenceHub(PresenceTracker presenceTracker, IUnitOfWork uow) : Hub
    {
        // ============================================================
        // PRESENCE TRACKING
        // ============================================================
        public override async Task OnConnectedAsync()
        {
            // Only announce the first connection; a second tab/device isn't news to anyone.
            var cameOnline = await presenceTracker.UserConnected(GetUserId(), Context.ConnectionId);
            if (cameOnline)
            {
                await Clients.Others.SendAsync("UserOnline", GetUserId());
            }

            var currentUsers = await presenceTracker.GetOnlineUsers();
            await Clients.Caller.SendAsync("GetOnlineUsers", currentUsers);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            // Only announce when the last tab/device closes; otherwise the user is still online.
            var wentOffline = await presenceTracker.UserDisconnected(GetUserId(), Context.ConnectionId);
            if (wentOffline)
            {
                await Clients.Others.SendAsync("UserOffline", GetUserId());
            }

            var currentUsers = await presenceTracker.GetOnlineUsers();
            await Clients.Caller.SendAsync("GetOnlineUsers", currentUsers);

            await base.OnDisconnectedAsync(exception);
        }


        // ============================================================
        // VIDEO CALL SIGNALING (GLOBALLY ACCESSIBLE)
        // ============================================================
        public async Task SendVideoCallInvitation(string recipientId, string callId, string roomName)
        {
            var callerId = GetUserId();
            if (callerId == recipientId) throw new HubException("You cannot call yourself.");

            var caller = await uow.MemberRepository.GetMemberByIdAsync(callerId);
            if (caller != null && !caller.IsVideoCallEnabled)
            {
                throw new HubException("VIP_REQUIRED: You need an active VIP subscription to make video calls.");
            }

            var connections = await PresenceTracker.GetConnectionsForUser(recipientId);
            if (connections == null || connections.Count == 0)
            {
                throw new HubException("The recipient is currently offline.");
            }

            await Clients.Clients(connections).SendAsync("IncomingVideoCall", new
            {
                callId,
                roomName,
                callerId,
                callerDisplayName = caller?.DisplayName ?? "User"
            });
        }

        public async Task AcceptVideoCall(string callerId, string callId)
        {
            var recipientId = GetUserId();
            var connections = await PresenceTracker.GetConnectionsForUser(callerId);

            if (connections == null || connections.Count == 0)
                throw new HubException("Caller is no longer online.");

            await Clients.Clients(connections).SendAsync("VideoCallAccepted", new { callId, acceptedBy = recipientId });
        }

        public async Task RejectVideoCall(string callerId, string callId)
        {
            var recipientId = GetUserId();
            var connections = await PresenceTracker.GetConnectionsForUser(callerId);
            if (connections == null || connections.Count == 0) return;

            await Clients.Clients(connections).SendAsync("VideoCallRejected", new { callId, rejectedBy = recipientId });
        }

        public async Task EndVideoCall(string otherUserId, string callId)
        {
            var callerId = GetUserId();
            var connections = await PresenceTracker.GetConnectionsForUser(otherUserId);
            if (connections == null || connections.Count == 0) return;

            await Clients.Clients(connections).SendAsync("VideoCallEnded", new { callId, endedBy = callerId });
        }

        private string GetUserId() => Context.User?.GetMemberId() ?? throw new InvalidOperationException("User ID not found in claims.");
    }
}
