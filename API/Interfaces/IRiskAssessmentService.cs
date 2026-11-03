namespace API.Interfaces
{
    public interface IRiskAssessmentService
    {
        Task<bool> IsSuspiciousLoginAsync(string userId, HttpContext context);
        string GetClientIp(HttpContext context);
    }
}
