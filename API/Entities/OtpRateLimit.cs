using Microsoft.EntityFrameworkCore;

namespace API.Entities
{
    // One counter per (email, purpose) so password-reset requests cannot exhaust the MFA login limit.
    [PrimaryKey(nameof(Email), nameof(Purpose))]
    public class OtpRateLimit
    {
        public string Email { get; set; } = null!;
        public string Purpose { get; set; } = null!; // OtpPurpose name
        public int Attempts { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
