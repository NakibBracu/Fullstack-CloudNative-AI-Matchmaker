using API.Entities;
using API.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace API.Data
{
    public class UserLoginHistoryRepository(AppDbContext context) : IUserLoginHistoryRepository
    {

        public async Task<bool> HasMatchingIpAsync(string userId, string ipAddress)
        {
            return await context.UserLoginHistories
                .AnyAsync(h => h.UserId == userId && h.IpAddress == ipAddress);
        }

        public async Task<bool> HasMatchingUserAgentAsync(string userId, string userAgent)
        {
            return await context.UserLoginHistories
                .AnyAsync(h => h.UserId == userId && h.UserAgent == userAgent);
        }

        public void AddLoginHistory(UserLoginHistory history)
        {
            context.UserLoginHistories.Add(history);
        }

    }
}
