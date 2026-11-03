namespace API.DTOs
{
    public class VerifyMfaDto
    {
        public required string Email { get; set; } // Needed to fetch the user after OTP is verified
        public required string ChallengeId { get; set; }
        public required string OtpCode { get; set; }
    }
}
