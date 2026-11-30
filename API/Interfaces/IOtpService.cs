using API.Enums;

namespace API.Interfaces
{
    public interface IOtpService
    {
        Task<bool> IsRateLimitedAsync(string email, OtpPurpose purpose);
        // binding: optional value the code is tied to (e.g. the phone number it was sent to).
        // Verification must pass the same binding, otherwise the code does not match.
        Task<(string ChallengeId, string PlainOtp)> GenerateOtpAsync(string email, OtpPurpose purpose, string? binding = null);

        // Fails (without spending an attempt) if the challenge was created for a different purpose.
        Task<(bool IsValid, string Email, int AttemptsLeft)> VerifyOtpWithAttemptsAsync(string challengeId, string plainOtp, OtpPurpose purpose, string? binding = null);
    }
}
