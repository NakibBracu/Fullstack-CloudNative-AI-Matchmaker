using API.Entities;

namespace API.Interfaces
{
    public interface IUserLoginHistoryRepository
    {
        Task<bool> HasMatchingIpAsync(string userId, string ipAddress);
        Task<bool> HasMatchingUserAgentAsync(string userId, string userAgent);
        void AddLoginHistory(UserLoginHistory history);
    }
}
