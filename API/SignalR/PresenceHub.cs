using API.Extensions;
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API.SignalR
{
    [Authorize]
    public record VideoCallJoinInfo(string RoomName, string? JitsiToken);

    public class PresenceHub(PresenceTracker presenceTracker, IUnitOfWork uow,
        VideoCallTracker videoCalls, IJitsiTokenService jitsiTokens) : Hub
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

                // Their last tab closed: drop their calls so nobody keeps ringing (or sees them "busy").
                // A call still ringing is cancelled for the other person. An accepted call needs no
                // message: the Jitsi room shows them leaving, and the other person hangs up there.
                foreach (var call in videoCalls.RemoveCallsFor(GetUserId()))
                {
                    if (call.Status != VideoCallStatus.Ringing) continue;
                    var other = await PresenceTracker.GetConnectionsForUser(call.OtherParty(GetUserId()));
                    await Clients.Clients(other).SendAsync("VideoCallEnded",
                        new { callId = call.CallId, endedBy = GetUserId(), reason = "offline" });
                }
            }

            var currentUsers = await presenceTracker.GetOnlineUsers();
            await Clients.Caller.SendAsync("GetOnlineUsers", currentUsers);

            await base.OnDisconnectedAsync(exception);
        }


        // ============================================================
        // VIDEO CALL SIGNALING
        // ============================================================
        // The call itself is created by POST api/videocalls/{recipientId}, which records it in
        // VideoCallTracker. Every method below only takes a callId and checks that record, so a
        // user can only ring, accept, reject or end a call they are really part of.

        public async Task SendVideoCallInvitation(string callId)
        {
            var callerId = GetUserId();

            var caller = await uow.MemberRepository.GetMemberByIdAsync(callerId);
            if (caller == null || !caller.IsVideoCallEnabled)
            {
                videoCalls.End(callId, callerId);
                throw new HubException("VIP_REQUIRED: You need an active VIP subscription to make video calls.");
            }

            var call = videoCalls.MarkInvitationSent(callId, callerId)
                ?? throw new HubException("This call is no longer available.");

            var connections = await PresenceTracker.GetConnectionsForUser(call.RecipientId);
            if (connections.Count == 0)
            {
                videoCalls.End(callId, callerId);
                throw new HubException("The recipient is currently offline.");
            }

            // No room name here: the recipient gets it (with their own Jitsi token) only by accepting.
            await Clients.Clients(connections).SendAsync("IncomingVideoCall", new
            {
                callId = call.CallId,
                callerId = call.CallerId,
                callerDisplayName = call.CallerDisplayName
            });
        }

        public async Task<VideoCallJoinInfo> AcceptVideoCall(string callId)
        {
            var recipientId = GetUserId();
            var call = videoCalls.Accept(callId, recipientId)
                ?? throw new HubException("This call is no longer available.");

            var callerConnections = await PresenceTracker.GetConnectionsForUser(call.CallerId);
            if (callerConnections.Count == 0)
            {
                videoCalls.End(callId, recipientId);
                throw new HubException("The caller is no longer online.");
            }

            await Clients.Clients(callerConnections).SendAsync("VideoCallAccepted",
                new { callId, acceptedBy = recipientId });
            await DismissRingingOnOtherTabs(recipientId, callId);

            var me = await uow.MemberRepository.GetMemberByIdAsync(recipientId);
            return new VideoCallJoinInfo(call.RoomName,
                jitsiTokens.CreateRoomToken(call.RoomName, recipientId, me?.DisplayName ?? "User", me?.ImageUrl));
        }

        public async Task RejectVideoCall(string callId)
        {
            var recipientId = GetUserId();
            var call = videoCalls.Reject(callId, recipientId);
            if (call == null) return;

            var callerConnections = await PresenceTracker.GetConnectionsForUser(call.CallerId);
            await Clients.Clients(callerConnections).SendAsync("VideoCallRejected",
                new { callId, rejectedBy = recipientId });
            await DismissRingingOnOtherTabs(recipientId, callId);
        }

        /// <summary>Hang up an accepted call, or cancel one that is still ringing. Safe to call twice.</summary>
        public async Task EndVideoCall(string callId)
        {
            var userId = GetUserId();
            var wasRinging = videoCalls.Get(callId)?.Status == VideoCallStatus.Ringing;
            var call = videoCalls.End(callId, userId);
            if (call == null) return;

            var otherConnections = await PresenceTracker.GetConnectionsForUser(call.OtherParty(userId));
            await Clients.Clients(otherConnections).SendAsync("VideoCallEnded",
                new { callId, endedBy = userId, reason = wasRinging ? "cancelled" : "ended" });
        }

        /// <summary>The user answered (or declined) on one tab; stop the ringing on their other tabs.</summary>
        private async Task DismissRingingOnOtherTabs(string userId, string callId)
        {
            var others = (await PresenceTracker.GetConnectionsForUser(userId))
                .Where(c => c != Context.ConnectionId).ToList();
            if (others.Count > 0)
                await Clients.Clients(others).SendAsync("VideoCallAnsweredElsewhere", new { callId });
        }

        private string GetUserId() => Context.User?.GetMemberId() ?? throw new InvalidOperationException("User ID not found in claims.");
    }
}
