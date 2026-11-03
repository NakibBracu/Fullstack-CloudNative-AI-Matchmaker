namespace API.Interfaces
{
    public interface IOtpService
    {
        Task<bool> IsRateLimitedAsync(string email); // New method
        Task<(string ChallengeId, string PlainOtp)> GenerateOtpAsync(string email);
        Task<(bool IsValid, string Email)> VerifyOtpAsync(string challengeId, string plainOtp);

        // New overloaded method (used by OtpController)
        Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyOtpWithAttemptsAsync(string challengeId, string plainOtp);
    }
}
