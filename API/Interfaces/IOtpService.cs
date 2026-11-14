using API.Enums;

namespace API.Interfaces
{
    public interface IOtpService
    {
        Task<bool> IsRateLimitedAsync(string email, OtpPurpose purpose);
        Task<(string ChallengeId, string PlainOtp)> GenerateOtpAsync(string email, OtpPurpose purpose);

        // Fails (without spending an attempt) if the challenge was created for a different purpose.
        Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyOtpWithAttemptsAsync(string challengeId, string plainOtp, OtpPurpose purpose);
    }
}
