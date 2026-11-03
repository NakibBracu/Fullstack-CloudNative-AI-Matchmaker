using System.Collections.Concurrent;

namespace API.SignalR
{
    public class PresenceTracker
    {
        //we built in memory tracker
        // userId and ConnectionID in inner
        private static readonly ConcurrentDictionary<string,
            ConcurrentDictionary<string, byte>> OnlineUsers = new();

        public Task UserConnected(string userId, string connectionId)
        {

            //if userId is not in the dictionary, we will add it with a new ConcurrentDictionary for connectionIds
            //if userId is already in the dictionary, we will get the existing ConcurrentDictionary for connectionIds
            //we use GetOrAdd method to achieve this
            //we use ConcurrentDictionary<string, byte> as the value type for the inner dictionary because we only need to store the connectionIds and we don't need to store any additional information. The byte value is just a placeholder and is not used.
            //we use TryAdd method to add the connectionId to the inner dictionary. If the connectionId is already in the inner dictionary, TryAdd will return false and we will not add it again.
            //we return Task.CompletedTask to indicate that the operation is complete and there is no result to return.
            var connections = OnlineUsers.GetOrAdd(userId, _ => new ConcurrentDictionary<string, byte>());
            connections.TryAdd(connectionId, 0);
            return Task.CompletedTask;
        }


        public Task UserDisconnected(string userId, string connectionId)
        {
            //if userId is in the dictionary, we will get the existing ConcurrentDictionary for connectionIds
            //we use TryRemove method to remove the connectionId from the inner dictionary. If the connectionId is not in the inner dictionary, TryRemove will return false and we will not remove it.
            //if the inner dictionary is empty after removing the connectionId, we will remove the userId from the outer dictionary. We use TryRemove method to remove the userId from the outer dictionary. If the userId is not in the outer dictionary, TryRemove will return false and we will not remove it.
            //we return Task.CompletedTask to indicate that the operation is complete and there is no result to return.
            if (OnlineUsers.TryGetValue(userId, out var connections))
            {
                connections.TryRemove(connectionId, out _);
                if (connections.IsEmpty)
                {
                    OnlineUsers.TryRemove(userId, out _);
                }
            }
            return Task.CompletedTask;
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
