using System.Collections.Concurrent;

namespace API.SignalR
{
    public class PresenceTracker
    {
        // In-memory "guest book": userId -> set of that user's live connectionIds
        // (one per tab/device). The inner dictionary's byte value is an unused placeholder.
        private static readonly ConcurrentDictionary<string,
            ConcurrentDictionary<string, byte>> OnlineUsers = new();

        // Connect/disconnect are check-then-act steps ("is this the first/last connection?"),
        // so they run under one lock. Without it, two tabs opening at the same moment could
        // both see "not first" and nobody would announce the user as online (or vice versa
        // on close). Reads below stay lock-free because the dictionaries are concurrent.
        private static readonly object TransitionLock = new();

        /// <summary>
        /// Records a new connection. Returns true only when this is the user's first
        /// connection, i.e. they just went from offline to online.
        /// </summary>
        public Task<bool> UserConnected(string userId, string connectionId)
        {
            bool cameOnline;
            lock (TransitionLock)
            {
                var connections = OnlineUsers.GetOrAdd(userId, _ => new ConcurrentDictionary<string, byte>());
                connections.TryAdd(connectionId, 0);
                cameOnline = connections.Count == 1;
            }
            return Task.FromResult(cameOnline);
        }

        /// <summary>
        /// Removes a connection. Returns true only when it was the user's last connection,
        /// i.e. they just went from online to offline. Closing one of several tabs returns false.
        /// </summary>
        public Task<bool> UserDisconnected(string userId, string connectionId)
        {
            var wentOffline = false;
            lock (TransitionLock)
            {
                if (OnlineUsers.TryGetValue(userId, out var connections))
                {
                    connections.TryRemove(connectionId, out _);
                    if (connections.IsEmpty)
                    {
                        OnlineUsers.TryRemove(userId, out _);
                        wentOffline = true;
                    }
                }
            }
            return Task.FromResult(wentOffline);
        }

        public Task<string[]> GetOnlineUsers()
        {
            var onlineUsers = OnlineUsers.Keys.OrderBy(k => k).ToArray();
            return Task.FromResult(onlineUsers);
        }

        public static Task<List<string>> GetConnectionsForUser(string userId)
        {
            if (OnlineUsers.TryGetValue(userId, out var connections))
            {
                return Task.FromResult(connections.Keys.ToList());
            }
            return Task.FromResult(new List<string>());
        }

    }
}
