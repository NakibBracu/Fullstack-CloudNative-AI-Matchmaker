namespace API.SignalR
{
    public enum VideoCallStatus { Ringing, Accepted }

    public enum StartCallResult { Created, CallerBusy, RecipientBusy }

    public sealed class ActiveVideoCall
    {
        public required string CallId { get; init; }
        public required string RoomName { get; init; }
        public required string CallerId { get; init; }
        public required string CallerDisplayName { get; init; }
        public required string RecipientId { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public VideoCallStatus Status { get; set; } = VideoCallStatus.Ringing;
        public DateTimeOffset? AcceptedAt { get; set; }
        public bool InvitationSent { get; set; }

        public bool IsParticipant(string userId) => userId == CallerId || userId == RecipientId;

        public string OtherParty(string userId) => userId == CallerId ? RecipientId : CallerId;
    }

    /// <summary>
    /// The server's record of every video call that is ringing or in progress.
    /// Every hub action (ring, accept, reject, end) is checked against this record,
    /// so only the two people in a call can act on it, and only in the right order.
    /// In memory, like PresenceTracker: fine for one API server (see the SignalR guide, release v2).
    /// </summary>
    public class VideoCallTracker(TimeProvider time)
    {
        /// <summary>How long a call may ring before it is cancelled as "no answer".</summary>
        public static readonly TimeSpan RingTimeout = TimeSpan.FromSeconds(45);

        /// <summary>Safety net: an accepted call record is dropped after this long.</summary>
        public static readonly TimeSpan MaxCallDuration = TimeSpan.FromHours(4);

        private readonly Dictionary<string, ActiveVideoCall> calls = new();
        private readonly object sync = new();

        public StartCallResult TryStart(string callerId, string callerDisplayName, string recipientId,
            out ActiveVideoCall? call)
        {
            lock (sync)
            {
                call = null;
                if (calls.Values.Any(c => c.IsParticipant(callerId))) return StartCallResult.CallerBusy;
                if (calls.Values.Any(c => c.IsParticipant(recipientId))) return StartCallResult.RecipientBusy;

                var callId = Guid.NewGuid().ToString("N");
                call = new ActiveVideoCall
                {
                    CallId = callId,
                    // Lowercase letters and digits only: this exact string is the Jitsi room
                    // and the "room" claim in the Jitsi token, so it must never be rewritten.
                    RoomName = $"matchmakingcall{callId}",
                    CallerId = callerId,
                    CallerDisplayName = callerDisplayName,
                    RecipientId = recipientId,
                    CreatedAt = time.GetUtcNow()
                };
                calls[callId] = call;
                return StartCallResult.Created;
            }
        }

        /// <summary>Marks the invitation as sent. Only the caller, only once, only while ringing.</summary>
        public ActiveVideoCall? MarkInvitationSent(string callId, string userId)
        {
            lock (sync)
            {
                if (!calls.TryGetValue(callId, out var call)) return null;
                if (call.CallerId != userId || call.Status != VideoCallStatus.Ringing || call.InvitationSent)
                    return null;
                call.InvitationSent = true;
                return call;
            }
        }

        /// <summary>Only the recipient can accept, and only a call that is still ringing.</summary>
        public ActiveVideoCall? Accept(string callId, string userId)
        {
            lock (sync)
            {
                if (!calls.TryGetValue(callId, out var call)) return null;
                if (call.RecipientId != userId || call.Status != VideoCallStatus.Ringing || !call.InvitationSent)
                    return null;
                call.Status = VideoCallStatus.Accepted;
                call.AcceptedAt = time.GetUtcNow();
                return call;
            }
        }

        /// <summary>Only the recipient can reject, and only while it is ringing. Removes the call.</summary>
        public ActiveVideoCall? Reject(string callId, string userId)
        {
            lock (sync)
            {
                if (!calls.TryGetValue(callId, out var call)) return null;
                if (call.RecipientId != userId || call.Status != VideoCallStatus.Ringing) return null;
                calls.Remove(callId);
                return call;
            }
        }

        /// <summary>Either participant can end (or cancel) the call. Removes it. Second call is a no-op.</summary>
        public ActiveVideoCall? End(string callId, string userId)
        {
            lock (sync)
            {
                if (!calls.TryGetValue(callId, out var call) || !call.IsParticipant(userId)) return null;
                calls.Remove(callId);
                return call;
            }
        }

        /// <summary>Removes calls that rang too long, and accepted calls past the safety limit.</summary>
        public List<ActiveVideoCall> RemoveExpired()
        {
            var now = time.GetUtcNow();
            lock (sync)
            {
                var expired = calls.Values.Where(c =>
                        (c.Status == VideoCallStatus.Ringing && now - c.CreatedAt >= RingTimeout) ||
                        (c.Status == VideoCallStatus.Accepted && now - c.AcceptedAt >= MaxCallDuration))
                    .ToList();
                foreach (var c in expired) calls.Remove(c.CallId);
                return expired;
            }
        }

        /// <summary>
        /// The user's last presence connection closed. All of their calls are removed so they
        /// never look "busy" afterwards. The caller of this decides whom to notify.
        /// </summary>
        public List<ActiveVideoCall> RemoveCallsFor(string userId)
        {
            lock (sync)
            {
                var theirs = calls.Values.Where(c => c.IsParticipant(userId)).ToList();
                foreach (var c in theirs) calls.Remove(c.CallId);
                return theirs;
            }
        }

        public ActiveVideoCall? Get(string callId)
        {
            lock (sync) return calls.GetValueOrDefault(callId);
        }
    }
}
