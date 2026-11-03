using API.Data;
using API.Interfaces;

namespace API.Services
{
    public class RiskAssessmentService : IRiskAssessmentService
    {
        private readonly IUnitOfWork _uow;

        public RiskAssessmentService(IUnitOfWork uow)
        {
            _uow = uow;
        }

        public string GetClientIp(HttpContext context)
        {
            var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwardedFor))
            {
                return forwardedFor.Split(',')[0].Trim();
            }

            return context.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
        }

        public async Task<bool> IsSuspiciousLoginAsync(string userId, HttpContext context)
        {
            var currentIp = GetClientIp(context);
            var currentUserAgent = context.Request.Headers.UserAgent.ToString();

            // 1. Time anomaly: Check Bangladesh Local Time (UTC+6) between 1:00 AM and 5:00 AM
            var bdTime = DateTime.UtcNow.AddHours(6);
            if (bdTime.Hour >= 1 && bdTime.Hour < 5)
            {
                return true;
            }

            // 2. Unrecognized IP address - Called via UnitOfWork
            var hasMatchingIp = await _uow.UserLoginHistoryRepository.HasMatchingIpAsync(userId, currentIp);
            if (!hasMatchingIp)
            {
                return true;
            }

            // 3. Unrecognized Device / Browser - Called via UnitOfWork
            var hasMatchingDevice = await _uow.UserLoginHistoryRepository.HasMatchingUserAgentAsync(userId, currentUserAgent);
            if (!hasMatchingDevice)
            {
                return true;
            }

            return false;
        }
    }
}
