using System.ComponentModel.DataAnnotations;

namespace API.Entities
{
    public class OtpRateLimit
    {
        [Key]
        public string Email { get; set; } = null!;
        public int Attempts { get; set; }
        public DateTime ExpiresAt { get; set; }
    }
}
